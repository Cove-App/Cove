using System.IO;
using Cove.Core.Commands;
using Cove.Core.Contracts;
using Cove.Core.Settings;
using Cove.Tests.Files.Jobs;

namespace Cove.Tests.Core.Commands;

public sealed class CommandHistoryTests
{
    private readonly FakeSettingsStore _settings = new();

    [Fact]
    public void TheNewestIsFirst_AndEachIsKeptOnce()
    {
        var history = new CommandHistory(_settings);

        history.Add("timer 10");
        history.Add("  compress   discord ");
        history.Add("Timer 10");

        Assert.Equal(new[] { "Timer 10", "compress discord" }, history.Recent);
    }

    [Fact]
    public void OnlyTheLastTwentyAreKept()
    {
        var history = new CommandHistory(_settings);

        for (var minutes = 1; minutes <= 25; minutes++)
        {
            history.Add($"timer {minutes}");
        }

        Assert.Equal(CommandHistory.Capacity, history.Recent.Count);
        Assert.Equal("timer 25", history.Recent[0]);
        Assert.Equal("timer 6", history.Recent[^1]);
    }

    [Fact]
    public void TheyAreStillThereAfterARestart()
    {
        // The real settings file, under the test output (inside the repo and git-ignored).
        var file = Path.Combine(AppContext.BaseDirectory, $"command-history-{Guid.NewGuid():N}.json");
        try
        {
            using (var settings = new JsonSettingsStore(file, new RecordingEventBus()))
            {
                new CommandHistory(settings).Add("timer 10");
                new CommandHistory(settings).Add("compress discord");
            }

            using var reopened = new JsonSettingsStore(file, new RecordingEventBus());
            Assert.Equal(new[] { "compress discord", "timer 10" }, new CommandHistory(reopened).Recent);
        }
        finally
        {
            File.Delete(file);
        }
    }

    [Fact]
    public void ADamagedList_IsReadAsFarAsPossible()
    {
        _settings.Save(CommandHistorySettings.SectionId, new CommandHistorySettings { Recent = ["timer 10", null!, " "] });
        Assert.Equal(new[] { "timer 10" }, new CommandHistory(_settings).Recent);

        _settings.Save(CommandHistorySettings.SectionId, new CommandHistorySettings { Recent = null! });
        Assert.Empty(new CommandHistory(_settings).Recent);
    }

    private sealed class FakeSettingsStore : ISettingsStore
    {
        private readonly Dictionary<string, object> _sections = new();

        public T Get<T>(string moduleId) where T : class, new() =>
            _sections.TryGetValue(moduleId, out var value) ? (T)value : new T();

        public void Save<T>(string moduleId, T value) where T : class, new() => _sections[moduleId] = value;

        public void Reset(string moduleId) => _sections.Remove(moduleId);
    }
}
