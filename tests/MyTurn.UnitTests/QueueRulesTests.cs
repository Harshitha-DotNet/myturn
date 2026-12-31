using MyTurn.Core;

namespace MyTurn.UnitTests;

public class QueueRulesTests
{
    private static readonly DateTime Nine = new(2026, 12, 30, 9, 0, 0, DateTimeKind.Utc);
    private readonly QueueDay _queue = new(doctorId: 1, new(2026, 12, 30), "demo");

    private void People(int count)
    {
        for (var i = 0; i < count; i++) _queue.Join($"Person {i + 1}", Guid.NewGuid(), "test", Nine).Problem.ShouldBeNull();
    }

    private int[] Line => [.. _queue.Waiting.Select(t => t.Number)];

    [Fact]
    public void The_doctor_finishes_and_then_reception_calls_in_the_order_people_joined()
    {
        People(3);
        _queue.CallNext("desk", Nine).ShouldBeNull();
        _queue.Current!.Number.ShouldBe(1);
        _queue.Finish(1, "dr", Nine).ShouldBeNull();
        _queue.Current.ShouldBeNull(); // the room is free, and nobody is called by itself
        _queue.Find(1)!.Status.ShouldBe(TicketStatus.Done);
        _queue.CallNext("desk", Nine).ShouldBeNull();
        _queue.Current!.Number.ShouldBe(2);
        Line.ShouldBe([3]);
    }

    [Fact]
    public void Nobody_is_called_while_the_doctor_is_busy()
    {
        People(3);
        _queue.CallNext("desk", Nine).ShouldBeNull();
        _queue.CallNext("desk", Nine)!.Code.ShouldBe("room_busy"); // also what a second press gets
        _queue.Current!.Number.ShouldBe(1);
        Line.ShouldBe([2, 3]);
    }

    [Fact]
    public void Finishing_someone_who_is_not_in_the_room_changes_nothing()
    {
        People(2);
        _queue.CallNext("desk", Nine);
        _queue.Finish(1, "dr", Nine).ShouldBeNull();
        _queue.CallNext("desk", Nine);
        _queue.Finish(1, "dr", Nine)!.Code.ShouldBe("moved_on"); // a second press on "Finished"
        _queue.Current!.Number.ShouldBe(2);
    }

    [Fact]
    public void Calling_with_nobody_waiting_says_so() => _queue.CallNext("desk", Nine)!.Code.ShouldBe("nobody");

    [Fact]
    public void Asking_twice_for_a_token_gives_the_same_token()
    {
        var request = Guid.NewGuid();
        var first = _queue.Join("Lakshmi", request, "phone", Nine).Ticket;
        var second = _queue.Join("Lakshmi", request, "phone", Nine).Ticket;
        second.ShouldBeSameAs(first);
        _queue.LastNumber.ShouldBe(1);
    }

    [Theory]
    [InlineData(5, new[] { 3, 4, 1, 5 })] // back after two people
    [InlineData(2, new[] { 1 })]          // nobody else is waiting
    [InlineData(3, new[] { 3, 1 })]
    public void Someone_who_missed_their_turn_comes_back_after_two_people(int people, int[] expected)
    {
        People(people);
        _queue.CallNext("desk", Nine);
        _queue.Missed(1, "desk", Nine).ShouldBeNull();
        _queue.CallNext("desk", Nine); // token 2 goes in
        _queue.Return(1, "phone", Nine).ShouldBeNull();
        Line.ShouldBe(expected);
        _queue.Return(1, "phone", Nine).ShouldBeNull(); // a second tap does not move them again
        Line.ShouldBe(expected);
    }

    [Fact]
    public void Only_someone_who_missed_a_turn_can_come_back()
    {
        People(2);
        _queue.CallNext("desk", Nine);
        _queue.Finish(1, "dr", Nine);
        _queue.Return(1, "phone", Nine)!.Code.ShouldBe("not_missed");
    }

    [Fact]
    public void Urgent_people_go_first_in_the_order_they_were_marked()
    {
        People(5);
        _queue.MakeUrgent(4, "Chest pain", "desk", Nine).ShouldBeNull();
        _queue.MakeUrgent(3, "High fever", "desk", Nine).ShouldBeNull();
        Line.ShouldBe([4, 3, 1, 2, 5]);
        _queue.Events.ShouldContain(e => e.Number == 4 && e.Note == "Chest pain");
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Urgent_needs_a_reason(string reason)
    {
        People(2);
        _queue.MakeUrgent(2, reason, "desk", Nine)!.Code.ShouldBe("reason");
        Line.ShouldBe([1, 2]);
    }

    [Fact]
    public void Leaving_moves_everyone_behind_up()
    {
        People(4);
        _queue.Leave(2, "phone", Nine).ShouldBeNull();
        Line.ShouldBe([1, 3, 4]);
        _queue.Waiting.Select(t => t.Position).ShouldBe([1, 2, 3]);
    }

    [Fact]
    public void Calling_someone_ends_a_delay()
    {
        People(1);
        _queue.Delay(20, "Emergency", "desk", Nine).ShouldBeNull();
        _queue.DelayedUntil.ShouldBe(Nine.AddMinutes(20));
        _queue.CallNext("desk", Nine);
        _queue.DelayedUntil.ShouldBeNull();
    }

    [Fact]
    public void A_closed_queue_takes_nobody()
    {
        People(2);
        _queue.Close("desk", Nine);
        _queue.Join("Late", Guid.NewGuid(), "phone", Nine).Problem!.Code.ShouldBe("closed");
        _queue.Tickets.ShouldAllBe(t => t.Status == TicketStatus.Left);
    }

    [Fact]
    public void Core_depends_on_nothing_but_dotnet() =>
        typeof(QueueDay).Assembly.GetReferencedAssemblies().ShouldAllBe(a => a.Name!.StartsWith("System"));
}
