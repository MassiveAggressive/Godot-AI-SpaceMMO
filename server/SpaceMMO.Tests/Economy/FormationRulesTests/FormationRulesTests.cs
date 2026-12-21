using SpaceMMO.Shared.Economy;

namespace SpaceMMO.Tests;

public class FormationRulesTests
{
    [Fact]
    public void Formations_are_bought_once_with_their_currency_and_then_chosen()
    {
        var state = HangarState.CreateStarter(credits: 1_000_000);
        Assert.Equal(HangarError.NotOwned, HangarRules.SelectFormation(state, FormationType.Ring).Error);
        Assert.Equal(HangarError.UnknownItem, HangarRules.BuyFormation(state, FormationType.Default).Error);

        var price = FormationCatalog.Get(FormationType.Ring).Price;
        var bought = HangarRules.BuyFormation(state, FormationType.Ring);
        Assert.True(bought.Ok);
        Assert.Equal(price, bought.Spent.Credits);
        Assert.Equal(1_000_000 - price, state.Credits);
        Assert.Equal(HangarError.AlreadyOwned, HangarRules.BuyFormation(state, FormationType.Ring).Error);
        Assert.Equal(FormationType.Default, state.ActiveFormation);

        var chosen = HangarRules.SelectFormation(state, FormationType.Ring);
        Assert.True(chosen.Ok);
        Assert.True(chosen.LoadoutChanged); // others see the new formation
        Assert.Equal(FormationType.Ring, state.ActiveFormation);
        Assert.True(HangarRules.SelectFormation(state, FormationType.Default).Ok);
    }

    [Fact]
    public void Eter_formations_take_eter()
    {
        var state = HangarState.CreateStarter(credits: 1_000_000);
        Assert.Equal(HangarError.NotEnoughEter, HangarRules.BuyFormation(state, FormationType.Heart).Error);
        state.Eter = 1_000_000;
        var bought = HangarRules.BuyFormation(state, FormationType.Heart);
        Assert.True(bought.Ok);
        Assert.Equal(new Payment(Eter: FormationCatalog.Get(FormationType.Heart).Price), bought.Spent);
        Assert.Equal(1_000_000 - FormationCatalog.Get(FormationType.Heart).Price, state.Eter);
    }

    [Fact]
    public void Normalize_drops_an_active_formation_that_is_not_owned()
    {
        var state = HangarState.CreateStarter();
        state.ActiveFormation = FormationType.Moth;
        state.Formations.Add((FormationType)200);
        state.Normalize();
        Assert.Equal(FormationType.Default, state.ActiveFormation);
        Assert.Empty(state.Formations);
    }

    [Fact]
    public void Every_formation_places_up_to_ten_drones_symmetrically()
    {
        foreach (var type in FormationCatalog.ForSale)
            for (var count = 1; count <= HangarRules.MaxDrones; count++)
            {
                var places = FormationCatalog.Places(type, count);
                Assert.Equal(count, places.Length);
                Assert.Equal(count, places.Distinct().Count());
                // Every place has its mirror image, except one on the centre line or the last of an odd count.
                var unmatched = places.Count(p => !places.Contains((-p.X, p.Y)));
                Assert.True(unmatched <= 1, $"{type} with {count}: {unmatched} places without a mirror image");
                Assert.All(places, p => Assert.True(p.X * p.X + p.Y * p.Y > 4.5f * 4.5f, $"{type}: {p} inside the ship"));
            }
    }
}
