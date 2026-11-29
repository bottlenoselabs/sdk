namespace MyWebApp.Contracts;

/// <summary>
///     A greeting from the API.
/// </summary>
/// <param name="Message">The greeting's text.</param>
public sealed record Greeting(string Message);
