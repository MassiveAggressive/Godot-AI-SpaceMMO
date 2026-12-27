using System.Text.Json.Serialization;
using LiteNetLib.Utils;
using SpaceMMO.Shared.Economy;

namespace SpaceMMO.Shared.Industry;

/// <summary>
/// Something being built, or a blueprint being researched or copied (<see cref="Kind"/>). It runs in real time, played or not: nothing counts down, the end is a time on the real clock
/// (<see cref="HangarState.UtcNowMs"/>) looked at when the pilot collects. The parts are gone from the station's inventory since the start and are
/// kept here, so calling the job off gives back just what it took, also if the recipe changed since.
/// </summary>
public sealed class IndustryJob
{
    public int Id { get; set; }
    public JobKind Kind { get; set; }
    /// <summary>The base (its map) it runs at: started, collected and called off only there.</summary>
    public int Station { get; set; }
    /// <summary>The <see cref="OwnedBlueprint"/> it is done with.</summary>
    public int Blueprint { get; set; }
    public Product Product { get; set; }
    /// <summary>The runs built; for research the level it reaches, for copies the runs of each.</summary>
    public int Runs { get; set; }
    /// <summary>How much it delivers: the runs times the batch when it was started; the levels researched; the copies.</summary>
    public int Count { get; set; }
    public Dictionary<PartType, int> Parts { get; set; } = new();
    /// <summary>Real time, Unix ms UTC.</summary>
    public long EndsMs { get; set; }
    /// <summary>How long it takes in all (ms).</summary>
    public long DurationMs { get; set; }

    /// <summary>Real time (ms) left; 0 once it can be collected.</summary>
    [JsonIgnore]
    public long LeftMs => Math.Max(0, EndsMs - HangarState.UtcNowMs());

    [JsonIgnore]
    public bool IsDone => LeftMs == 0;

    /// <summary>Research and copies have a slot of their own, beside those for building.</summary>
    [JsonIgnore]
    public bool IsBuild => Kind == JobKind.Build;

    public void Serialize(NetDataWriter writer)
    {
        writer.Put(Id);
        writer.Put((byte)Kind);
        writer.Put(Station);
        writer.Put(Blueprint);
        writer.Put(Product.ToId());
        writer.Put(Runs);
        writer.Put(Count);
        writer.Put((byte)Parts.Count);
        foreach (var (type, count) in Parts)
        {
            writer.Put((byte)type);
            writer.Put(count);
        }
        writer.Put(LeftMs); // the time left, so the reader's clock may differ from this one
        writer.Put(DurationMs);
    }

    public static IndustryJob Read(NetDataReader reader)
    {
        var job = new IndustryJob
        {
            Id = reader.GetInt(),
            Kind = (JobKind)reader.GetByte(),
            Station = reader.GetInt(),
            Blueprint = reader.GetInt(),
            Product = Product.FromId(reader.GetInt()),
            Runs = reader.GetInt(),
            Count = reader.GetInt(),
        };
        int parts = reader.GetByte();
        for (var i = 0; i < parts; i++) job.Parts[(PartType)reader.GetByte()] = reader.GetInt();
        job.EndsMs = HangarState.UtcNowMs() + reader.GetLong();
        job.DurationMs = reader.GetLong();
        return job;
    }
}
