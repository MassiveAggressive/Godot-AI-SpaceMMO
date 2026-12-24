using SpaceMMO.Shared.Economy;

namespace SpaceMMO.Tests;

public class SellTests
{
    [Fact]
    public void Special_items_cost_eter()
    {
        var state = Hangars.Veteran(credits: 10_000_000);
        Assert.Equal(HangarError.NotEnoughEter, HangarRules.BuyItem(state, ItemType.Laser4).Error);
        state.Eter = 700;
        var result = HangarRules.BuyItem(state, ItemType.Laser4);
        Assert.True(result.Ok);
        Assert.Equal(new Payment(Eter: 600), result.Spent); // logged like any purchase, in Eter
        Assert.True(result.Spent.IsSpending);
        Assert.Equal(100, state.Eter);
        Assert.Equal(10_000_000, state.Credits);
    }

    [Fact]
    public void Selling_an_item_takes_it_off_and_pays_half_in_its_currency()
    {
        var state = Hangars.Veteran(credits: 0);
        var laser = state.Items.First(item => item.Type == ItemType.Laser1);
        var result = HangarRules.SellItem(state, laser.Id);
        Assert.True(result.Ok);
        Assert.True(result.LoadoutChanged); // it was fitted
        Assert.Equal(ItemCatalog.Get(ItemType.Laser1).Price / 2, state.Credits);
        Assert.Null(state.FindItem(laser.Id));

        state.Eter = 600;
        HangarRules.BuyItem(state, ItemType.Laser4);
        var sold = HangarRules.SellItem(state, state.Items.Last().Id);
        Assert.Equal(300, state.Eter);
        Assert.Equal(new Payment(Eter: -300), sold.Spent);
        Assert.False(sold.Spent.IsSpending);
    }
}
