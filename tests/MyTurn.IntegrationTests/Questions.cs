namespace MyTurn.IntegrationTests;

/// <summary>A question and the note that answers it. Null means no note does, so reception must be asked.</summary>
public sealed record Labelled(string Question, string? Note);

public static class Questions
{
    /// <summary>Used to choose the minimum similarity.</summary>
    public static readonly Labelled[] ForChoosing =
    [
        new("Where do I collect my reports?", "Collecting test reports"),
        new("When will my blood results be ready?", "Collecting test reports"),
        new("Where can I buy my medicines?", "Pharmacy"),
        new("Where can I leave my bike?", "Parking"),
        new("Is there a washroom here?", "Toilets"),
        new("I am thirsty", "Drinking water and food"),
        new("Can I get a cup of tea?", "Drinking water and food"),
        new("Do you take credit cards?", "Paying the bill"),
        new("Is my health policy accepted?", "Insurance"),
        new("Can my husband come in with me?", "Bringing someone with you"),
        new("My mother cannot walk", "Wheelchairs"),
        new("Are you open on Sunday?", "Clinic hours"),
        new("I want to come again next week", "Booking the next visit"),
        new("Should I show my old prescription?", "What to bring"),
        new("How do I get on the internet?", "Wi-Fi"),
        new("They called my number and I was outside", "Missed your turn"),
        new("Who won the cricket match?", null),
        new("What is the capital of France?", null),
        new("How old is the doctor?", null),
        new("Can I get a job here?", null),
        new("Is there a cinema nearby?", null),
        new("Do you repair phones?", null),
        new("Tell me a joke", null),
        new("Can I bring my dog?", null),
    ];

    /// <summary>Never looked at while choosing. Only these count for the score.</summary>
    public static readonly Labelled[] ForScoring =
    [
        new("Which counter gives the scan report?", "Collecting test reports"),
        new("How do I pick up my lab results?", "Collecting test reports"),
        new("Is there a chemist in the building?", "Pharmacy"),
        new("Until what time can I buy tablets?", "Pharmacy"),
        new("Where should I put my car?", "Parking"),
        new("Do I have to pay for parking?", "Parking"),
        new("Where is the bathroom?", "Toilets"),
        new("I am hungry, is there something to eat?", "Drinking water and food"),
        new("Can I pay with my phone?", "Paying the bill"),
        new("When do I have to pay?", "Paying the bill"),
        new("Where do I show my insurance card?", "Insurance"),
        new("Can my daughter sit with me during the visit?", "Bringing someone with you"),
        new("My grandfather needs help getting inside", "Wheelchairs"),
        new("What time do you close?", "Clinic hours"),
        new("How do I make another appointment?", "Booking the next visit"),
        new("Which papers do I need?", "What to bring"),
        new("What is the Wi-Fi password?", "Wi-Fi"),
        new("I was late, did I lose my place?", "Missed your turn"),
        new("What is the weather tomorrow?", null),
        new("Who is the prime minister?", null),
        new("Can you order me a taxi?", null),
        new("Where can I buy shoes?", null),
        new("How do I learn to swim?", null),
        new("What is two plus two?", null),
        new("Do you sell flowers?", null),
        new("Is the doctor married?", null),
        new("Can I charge my laptop?", null),
        new("Which bus goes to the airport?", null),
    ];
}
