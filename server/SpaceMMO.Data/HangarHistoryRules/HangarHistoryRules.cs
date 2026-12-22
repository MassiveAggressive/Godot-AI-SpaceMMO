using Microsoft.EntityFrameworkCore;

namespace SpaceMMO.Data;

/// <summary>
/// How long hangar copies (<see cref="HangarHistory"/>) are kept: a pilot's <see cref="KeepLatest"/> newest, the last
/// copy of each day for <see cref="KeepDays"/> days, and copies taken because a load dropped data
/// (<see cref="HangarHistoryReasons.LoadLoss"/>) or the pilot started over (<see cref="HangarHistoryReasons.Reset"/>; the rare and precious ones) for <see cref="KeepLossDays"/> days, at
/// most <see cref="KeepLatest"/> of them. Days are UTC days.
/// </summary>
public static class HangarHistoryRules
{
    public const int KeepLatest = 20;
    public const int KeepDays = 30;
    public const int KeepLossDays = 90;

    /// <summary>Deletes the copies of these pilots that are no longer kept. Returns how many were deleted.</summary>
    public static int Prune(SpaceMmoDbContext db, long[] pilotIds)
    {
        if (pilotIds.Length == 0) return 0;
        var loss = HangarHistoryReasons.LoadLoss;
        var reset = HangarHistoryReasons.Reset;
        return db.Database.ExecuteSql($"""
            DELETE FROM hangar_history WHERE id IN (
                SELECT id FROM (
                    SELECT id, reason, created_at,
                        row_number() OVER (PARTITION BY pilot_id ORDER BY created_at DESC, id DESC) AS newest,
                        row_number() OVER (PARTITION BY pilot_id, (created_at AT TIME ZONE 'UTC')::date
                                           ORDER BY created_at DESC, id DESC) AS of_day,
                        row_number() OVER (PARTITION BY pilot_id, reason IN ({loss}, {reset})
                                           ORDER BY created_at DESC, id DESC) AS of_kind
                    FROM hangar_history WHERE pilot_id = ANY({pilotIds})
                ) copies
                WHERE NOT (newest <= {KeepLatest}
                    OR (of_day = 1 AND created_at > now() - make_interval(days => {KeepDays}))
                    OR (reason IN ({loss}, {reset}) AND of_kind <= {KeepLatest}
                        AND created_at > now() - make_interval(days => {KeepLossDays}))))
            """);
    }
}
