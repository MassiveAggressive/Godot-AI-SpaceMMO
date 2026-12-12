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
    public void Short_key_is_refused() =>
        Assert.Throws<ArgumentException>(() => new GameTokens(new byte[16]));
}
