using System.Security.Cryptography;
using SpaceMMO.Data;

namespace SpaceMMO.Tests;

public class GameTokensTests
{
    private readonly GameTokens _tokens = new(RandomNumberGenerator.GetBytes(64));

    [Fact]
    public void Ticket_round_trips()
    {
        var ticket = _tokens.CreateTicket(7, 42, "Kaptan_Şule");
        var parsed = _tokens.ValidateTicket(ticket);

        Assert.NotNull(parsed);
        Assert.Equal(7, parsed.AccountId);
        Assert.Equal(42, parsed.PilotId);
        Assert.Equal("Kaptan_Şule", parsed.PilotName);
        Assert.False(string.IsNullOrEmpty(parsed.TicketId));
        Assert.Null(parsed.Hull); // the account API's tickets: fully repaired
        Assert.Null(parsed.Shield);
    }

    [Fact]
    public void Handover_ticket_carries_hull_and_shield()
    {
        var parsed = _tokens.ValidateTicket(_tokens.CreateTicket(7, 42, "Abc", health: (1234, 56)))!;
        Assert.Equal(1234, parsed.Hull);
        Assert.Equal(56, parsed.Shield);
    }

    [Fact]
    public void Only_zone_server_tickets_are_handovers()
    {
        Assert.False(_tokens.ValidateTicket(_tokens.CreateTicket(7, 42, "Abc"))!.Handover);
        var handover = _tokens.ValidateTicket(_tokens.CreateTicket(7, 42, "Abc", handover: true))!;
        Assert.True(handover.Handover);
        Assert.Null(handover.Hull);
    }

    [Fact]
    public void Every_ticket_has_its_own_id()
    {
        var first = _tokens.ValidateTicket(_tokens.CreateTicket(1, 1, "Abc"))!;
        var second = _tokens.ValidateTicket(_tokens.CreateTicket(1, 1, "Abc"))!;
        Assert.NotEqual(first.TicketId, second.TicketId);
    }

    [Fact]
    public void Expired_ticket_is_rejected()
    {
        var ticket = _tokens.CreateTicket(1, 1, "Abc", DateTimeOffset.UtcNow - TimeSpan.FromMinutes(5));
        Assert.Null(_tokens.ValidateTicket(ticket));
    }

    [Fact]
    public void Session_token_is_not_a_ticket()
    {
        var (session, _) = _tokens.CreateSession(1);
        Assert.Null(_tokens.ValidateTicket(session));
    }

    [Fact]
    public void Ticket_signed_with_another_key_is_rejected()
    {
        var other = new GameTokens(RandomNumberGenerator.GetBytes(64));
        Assert.Null(_tokens.ValidateTicket(other.CreateTicket(1, 1, "Abc")));
    }

    [Fact]
    public void Tampered_ticket_is_rejected()
    {
        var ticket = _tokens.CreateTicket(1, 1, "Abc");
        var parts = ticket.Split('.');
        // Swap the payload for one claiming another pilot, keeping the original signature.
        var otherPayload = _tokens.CreateTicket(1, 999, "Abc").Split('.')[1];
        Assert.Null(_tokens.ValidateTicket($"{parts[0]}.{otherPayload}.{parts[2]}"));
        Assert.Null(_tokens.ValidateTicket("not a token"));
        Assert.Null(_tokens.ValidateTicket(""));
    }

    [Fact]
    public void Remember_token_round_trips()
    {
        var stamp = GameTokens.RememberStamp("hash-of-the-password");
        var parsed = _tokens.ValidateRemember(_tokens.CreateRemember(7, stamp));
        Assert.Equal((7L, stamp), parsed);
    }

    [Fact]
    public void Remember_token_is_neither_session_nor_ticket()
    {
        var remember = _tokens.CreateRemember(7, "stamp");
        var (session, _) = _tokens.CreateSession(7);
        Assert.Null(_tokens.ValidateTicket(remember));
        Assert.Null(_tokens.ValidateRemember(session));
        Assert.Null(_tokens.ValidateRemember(_tokens.CreateTicket(7, 1, "Abc")));
        Assert.Null(_tokens.ValidateRemember("not a token"));
    }

    [Fact]
    public void Expired_or_foreign_remember_token_is_rejected()
    {
        var old = _tokens.CreateRemember(7, "stamp", DateTimeOffset.UtcNow - GameTokens.RememberLifetime - TimeSpan.FromMinutes(1));
        Assert.Null(_tokens.ValidateRemember(old));
        var other = new GameTokens(RandomNumberGenerator.GetBytes(64));
        Assert.Null(_tokens.ValidateRemember(other.CreateRemember(7, "stamp")));
    }

    [Fact]
    public void Remember_stamp_follows_the_password_hash()
    {
        Assert.Equal(GameTokens.RememberStamp("a"), GameTokens.RememberStamp("a"));
        Assert.NotEqual(GameTokens.RememberStamp("a"), GameTokens.RememberStamp("b"));
        Assert.Equal(16, GameTokens.RememberStamp("a").Length);
    }

    [Fact]
    public void Short_key_is_refused() =>
        Assert.Throws<ArgumentException>(() => new GameTokens(new byte[16]));

    [Fact]
    public void Sell_unlock_tokens_name_their_account_and_are_no_other_token()
    {
        Assert.Equal(7, _tokens.ValidateSellUnlock(_tokens.CreateSellUnlock(7)));
        Assert.Null(_tokens.ValidateSellUnlock(_tokens.CreateTicket(7, 42, "x")));
        Assert.Null(_tokens.ValidateTicket(_tokens.CreateSellUnlock(7)));
        Assert.True(_tokens.ValidateTicket(_tokens.CreateTicket(7, 42, "x", handover: true, sellUnlocked: true))!.SellUnlocked);
    }
}
