using LiteNetLib.Utils;
using SpaceMMO.Shared.Economy;

namespace SpaceMMO.Shared.Protocol;

/// <summary>
/// Client -> server: moves things picked in the inventory to <see cref="To"/>, or (<see cref="Sell"/>) sells the materials among them:
/// <see cref="Ids"/> are items, drones and pets, <see cref="Goods"/> what is kept by number in <see cref="From"/>
/// (<see cref="StorageRules"/>). What cannot go is skipped; the server answers with one <see cref="HangarPacket"/>.
/// </summary>
public readonly record struct StoragePacket(bool Sell, Place From, Place To, IReadOnlyList<int> Ids, IReadOnlyList<Goods> Goods) : IPacket
{
    /// <summary>Most things, and most kinds of goods, in one packet.</summary>
    public const int MaxThings = 200;

    public PacketType Type => PacketType.Storage;

    public void Serialize(NetDataWriter writer)
    {
        writer.Put(Sell);
        From.Serialize(writer);
        To.Serialize(writer);
        writer.Put((ushort)Math.Min(Ids.Count, MaxThings));
        foreach (var id in Ids.Take(MaxThings)) writer.Put(id);
        writer.Put((ushort)Math.Min(Goods.Count, MaxThings));
        foreach (var one in Goods.Take(MaxThings))
        {
            writer.Put((byte)one.Kind);
            writer.Put(one.Type);
            writer.Put(one.Count);
        }
    }

    public static StoragePacket Read(NetDataReader reader)
    {
        var sell = reader.GetBool();
        var (from, to) = (Place.Read(reader), Place.Read(reader));
        var ids = new int[Math.Min(reader.GetUShort(), (ushort)MaxThings)];
        for (var i = 0; i < ids.Length; i++) ids[i] = reader.GetInt();
        var goods = new Goods[Math.Min(reader.GetUShort(), (ushort)MaxThings)];
        for (var i = 0; i < goods.Length; i++) goods[i] = new Goods((GoodsKind)reader.GetByte(), reader.GetInt(), reader.GetInt());
        return new StoragePacket(sell, from, to, ids, goods);
    }

    public bool Equals(StoragePacket other) => Sell == other.Sell && From == other.From && To == other.To
        && Ids.SequenceEqual(other.Ids) && Goods.SequenceEqual(other.Goods);

    public override int GetHashCode() => HashCode.Combine(Sell, From, To, Ids.Count, Goods.Count);
}
