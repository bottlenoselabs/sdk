// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using Microsoft.Extensions.Logging;
using static bottlenoselabs.DnaEngine.Tests.WorldTests;

namespace bottlenoselabs.DnaEngine.Tests;

[Collection(nameof(CheckTests))]
[CollectionDefinition(nameof(CheckTests), DisableParallelization = true)]
public sealed partial class CheckTests : IDisposable
{
    private readonly ILogger _logger = Checks.Logger;
    private readonly ListLoggerFactory _failures = new();

    public CheckTests()
    {
        Checks.Logger = _failures;
    }

    public void Dispose()
    {
        Checks.Logger = _logger;
        _failures.Dispose();
    }

    [Fact]
    public void ChecksAreOnInTests()
    {
        Assert.True(Checks.IsEnabled);
    }

    [Fact]
    public void AGameCanCheckToo()
    {
        Checks.Fail("The door opens before the player enters.");

        Assert.Equal("The door opens before the player enters.", Assert.Single(_failures.Messages));
    }

    [Fact]
    public void AnEntryPastTheLogHistoryIsNothing()
    {
        var history = new LogHistory();
        history.Add(LogLevel.Information, "Game", "Hello");

        Assert.Equal(default, history[1]);
        Assert.Equal("LogHistory gives an entry from 0 to 0, not 1.", Assert.Single(_failures.Messages));
    }

    [Fact]
    public void TwoCommandsCantHaveTheSameName()
    {
        var commands = new Commands();
        var jump = new Command("jump", "Jumps", static _ => string.Empty);
        commands.Add(jump);

        commands.Add(new Command("JUMP", "Jumps", static _ => string.Empty));

        Assert.True(commands.TryGet("jump", out var command));
        Assert.Same(jump, command);
        Assert.Equal(
            "Commands.Add adds a command with a name of its own, and there's a command named 'JUMP' already.",
            Assert.Single(_failures.Messages));
    }

    [Theory]
    [InlineData("")]
    [InlineData("two words")]
    [InlineData("quote\"d")]
    [InlineData("tab\t")]
    public void ANameCantHaveSpacesOrQuotes(string name)
    {
        _ = new Command(name, "Does something", static _ => string.Empty);

        Assert.Equal(
            $"A command's name isn't empty, and has no spaces or quotes, unlike '{name}'.",
            Assert.Single(_failures.Messages));
    }

    [Fact]
    public void OnlyTheLastParametersCanBeOptional()
    {
        _ = new Command("say", "Says something", static _ => string.Empty)
        {
            Parameters = [new CommandParameter("times", "int") { IsOptional = true }, new CommandParameter("text", "string")]
        };

        Assert.Equal(
            "Only the last parameters of a command can be optional, and 'text' comes after one that is.",
            Assert.Single(_failures.Messages));
    }

    [Fact]
    public void ARandomNumberOutsideItsRangeIsTheMinimum()
    {
        var random = new RandomNumbers(11);

        Assert.Equal(0, random.Next(-1));
        Assert.Equal(2, random.Next(2, 1));
        Assert.Equal(2, _failures.Messages.Count);
    }

    [Fact]
    public void AJobCantAddToAListThatIsntItsField()
    {
        var logger = new ProblemLogger();
        using var jobs = new Jobs(logger, workerThreadCount: 2, backgroundThreadCount: 1);
        using var numbers = new JobList<int>(jobs, "Numbers");

        jobs.Schedule(new AddToHiddenListJob { Holder = new ListHolder(numbers) }).Wait();

        Assert.Equal(0, numbers.Count);
        Assert.Equal(
            "The JobList 'Numbers' is added to by a job or a system that doesn't have it as a field, so its items would have no order. Make the list a field of the job or the system. The item is left out.",
            Assert.Single(_failures.Messages));
        Assert.Empty(logger.Messages);
    }

    [Fact]
    public void AQueryDoesntFollowTheChangesOfComponentsThatArentInTables()
    {
        var query = new SystemQuery("BurnSystem");
        var builder = new SystemQueryBuilder(query);

        builder.Changed<Burning>();
        builder.Changed<Gravity>();
        builder.Changed<Likes>();
        Assert.Empty(query.Terms);
        Assert.False(query.HasChangedTerms);
        Assert.Equal(3, _failures.Messages.Count);
        Assert.Contains(
            _failures.Messages,
            static message => message.StartsWith("SystemQueryBuilder.Changed<Likes> is for components that entities have in tables", StringComparison.Ordinal));

        builder.Changed<Position>();
        Assert.Equal(new SystemTerm(ComponentType.Of<Position>(), SystemTermKind.Changed), Assert.Single(query.Terms));
        Assert.True(query.HasChangedTerms);
        Assert.Equal(3, _failures.Messages.Count);
    }

    private sealed record ListHolder(JobList<int> List);

    private partial struct AddToHiddenListJob : IJob
    {
        public ListHolder Holder;

        public void Execute()
        {
            Holder.List.Add(1);
        }
    }
}
