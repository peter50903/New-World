using NewWorld.Rpg;
using WorldSimulation.Core.World.Demo;
using Xunit;

namespace WorldSimulation.Core.Tests;

/// <summary>New-World 介-29：功績簿——跨人生的偉業收集。</summary>
public sealed class DeedBookTests
{
    private static LifeSession Born(ulong start = 5)
    {
        var options = new NewLifeOptions { Seed = 4, MapSize = DemoMapSize.Small, PrehistoryYears = 20, StartNumber = start };
        return LifeSession.Start(NewLifeStarter.Start(options), options);
    }

    [Fact]
    public void OnlyTheFirstTimeIsNew()
    {
        var book = new DeedBook();
        var s = Born();
        var deed = LifeSession.DeedNames[0];
        s.Character.Deeds.Add(deed);
        Assert.Equal(new[] { deed }, book.Record(s));
        Assert.Equal(s.Character.Name, book.Deeds[deed].Holder);
        Assert.Equal(1, book.Collected);

        var other = Born(6);
        other.Character.Deeds.Add(deed);
        Assert.Empty(book.Record(other));
        Assert.Equal(s.Character.Name, book.Deeds[deed].Holder); // 只記第一個人
        Assert.Equal(2, book.Lives);
    }

    [Fact]
    public void SavesAndLoads()
    {
        var path = Path.Combine(Path.GetTempPath(), $"deed_book_{Guid.NewGuid():N}.json");
        try
        {
            var book = new DeedBook();
            var s = Born();
            s.Character.Deeds.Add(LifeSession.DeedNames[1]);
            book.Record(s);
            book.Save(path);
            var again = DeedBook.Load(path);
            Assert.Equal(1, again.Lives);
            Assert.Equal(book.Deeds[LifeSession.DeedNames[1]], again.Deeds[LifeSession.DeedNames[1]]);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void ABrokenFileStartsEmpty()
    {
        var path = Path.Combine(Path.GetTempPath(), $"deed_book_{Guid.NewGuid():N}.json");
        try
        {
            File.WriteAllText(path, "{ 這不是 JSON");
            var book = DeedBook.Load(path);
            Assert.Empty(book.Deeds);
            Assert.Equal(0, book.Lives);
            Assert.Empty(DeedBook.Load(path + ".missing").Deeds);
        }
        finally
        {
            File.Delete(path);
        }
    }
}
