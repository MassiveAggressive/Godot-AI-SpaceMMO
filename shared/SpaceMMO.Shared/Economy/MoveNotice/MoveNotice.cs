using System.Text.Json.Serialization;
using LiteNetLib.Utils;

namespace SpaceMMO.Shared.Economy;

/// <summary>
/// Told once to a pilot whose hangar was saved before things had a place: everything was put at one station, and what several ships
/// shared stayed on one of them. The pilot puts it away after reading it (<see cref="Protocol.HangarActionType.DismissMoveNotice"/>).
/// </summary>
public sealed class MoveNotice
{
    /// <summary>The station (its map) everything not on the ship flown was put at.</summary>
    public int Station { get; set; }
    /// <summary>The ships that lost something to another ship, and how many things.</summary>
    public List<EmptiedShip> Ships { get; set; } = [];
    /// <summary>Things had places already; only parts, blueprints and jobs were put at the station now, and the saved layout became named fittings.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool OnlyIndustry { get; set; }

    public void Serialize(NetDataWriter writer)
    {
        writer.Put(Station);
        writer.Put(OnlyIndustry);
        writer.Put((byte)Ships.Count);
        foreach (var (ship, things) in Ships)
        {
            writer.Put(ship.Value);
            writer.Put((ushort)things);
        }
    }

    public static MoveNotice Read(NetDataReader reader)
    {
        var notice = new MoveNotice { Station = reader.GetInt(), OnlyIndustry = reader.GetBool() };
        int ships = reader.GetByte();
        for (var i = 0; i < ships; i++) notice.Ships.Add(new EmptiedShip(new ShipId(reader.GetInt()), reader.GetUShort()));
        return notice;
    }
}
