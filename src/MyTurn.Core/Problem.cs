namespace MyTurn.Core;

/// <summary>A normal "no" from the rules, such as "that person was already called". Null means it worked.</summary>
public sealed record Problem(string Code, string Message);
