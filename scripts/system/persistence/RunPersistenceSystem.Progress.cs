// SPD 4.0.3 (0fbf411d), Rankings, Badges, Document. GPL-3.0-or-later.
// Pixel Dungeon © 2012–2015 Oleg Dolya, Shattered Pixel Dungeon © 2014–2026 Evan Debenham.
using System.Text.Json;
using MyShatteredPixelDungeon.scripts.cqrs.persistence;
using MyShatteredPixelDungeon.scripts.cqrs.persistence.events;
using MyShatteredPixelDungeon.scripts.cqrs.run;
using MyShatteredPixelDungeon.scripts.model.dungeon;
using MyShatteredPixelDungeon.scripts.model.run;
using MyShatteredPixelDungeon.scripts.persistence;
using MyShatteredPixelDungeon.scripts.world.items;

namespace MyShatteredPixelDungeon.scripts.system.persistence;

public sealed partial class RunPersistenceSystem
{
    private readonly SemaphoreSlim _profileGate = new(1, 1);

    private string? ProfileRoot => _store is AtomicFileRunSaveStore disk
        ? Path.Combine(disk.RootDirectory, "profile") : null;

    public async Task QueryProgressAsync(RequestId request, CancellationToken cancellationToken)
    {
        if (!request.IsValid) throw new ArgumentException("Invalid progress request.", nameof(request));
        await _profileGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        PlayerProgressReadyEvent message;
        try
        {
            string? root = ProfileRoot;
            if (playerProgress.Current == null || playerProgress.Directory != root)
            {
                PlayerProgress current = new();
                string? error = null;
                if (root != null)
                {
                    try
                    {
                        await using var stream = File.OpenRead(Path.Combine(root, "progress.json"));
                        if (stream.Length > 1024 * 1024) throw new InvalidDataException("Progress file too large.");
                        var data = await JsonSerializer.DeserializeAsync<PlayerProgress>(stream, cancellationToken: cancellationToken)
                            .ConfigureAwait(false);
                        if (data == null || !data.Valid()) throw new InvalidDataException("Invalid progress document.");
                        current = data;
                    }
                    catch (Exception e) when (e is DirectoryNotFoundException or FileNotFoundException)
                    {
                        current = new();
                    }
                    catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidDataException or JsonException)
                    {
                        error = $"Player progress is read-only. {e.Message}";
                    }
                }
                playerProgress.Directory = root;
                playerProgress.Current = current;
                playerProgress.ReadError = error;
                playerProgress.Dirty = false;
            }
            message = new(request, null, playerProgress.Current, await FlushProgressAsync().ConfigureAwait(false));
        }
        finally { _profileGate.Release(); }
        events.Publish(message);
    }

    // 由已通过会话门的操作调用。先更新模型，写入失败时保留内存副本并在下个稳定边界重试。
    internal async Task RecordProgressAsync(RunRequestContext context)
    {
        if (dungeonModel.BoundRunId != context.RunId || dungeonModel.Hero is not { } hero) return;
        await _profileGate.WaitAsync().ConfigureAwait(false);
        PlayerProgressReadyEvent message;
        try
        {
            if (playerProgress.Current is not { } old || playerProgress.Directory != ProfileRoot) return;
            var next = old with
            {
                Pages = old.Pages | hero.Quests.Pages,
                ReadPages = old.ReadPages | hero.Milestones.ReadPages,
                EnteredSewers = true,
                Discoveries = old.Discoveries.Union(CatalogDiscovery.Observed(hero)),
                SlainKinds = old.SlainKinds | hero.Milestones.SlainKinds,
                Badges = old.Badges | (hero.CustomSeed == null ? hero.Milestones.Badges : PlayerBadges.None)
            };
            if (dungeonModel.IsGameOver && next.Rankings.All(r => r.Id != context.RunId.Value))
                next = AddRanking(next, CaptureRanking(context.RunId, hero));
            if (old == next && !playerProgress.Dirty) return;
            playerProgress.Current = next;
            playerProgress.Dirty = true;
            message = new(context.RequestId, context.RunId, next, await FlushProgressAsync().ConfigureAwait(false));
        }
        finally { _profileGate.Release(); }
        events.Publish(message);
    }

    internal async Task ReadLibraryPageAsync(RequestId request, int index, CancellationToken token)
    {
        if (!request.IsValid) throw new ArgumentException("Invalid progress request.", nameof(request));
        await _profileGate.WaitAsync(token).ConfigureAwait(false);
        PlayerProgressReadyEvent message;
        try
        {
            if (playerProgress.Current is not { } progress || playerProgress.Directory != ProfileRoot ||
                index is < 0 or >= 53 || (progress.Pages & (1UL << index)) == 0)
                message = new(request, null, playerProgress.Current ?? new(), "Journal page unavailable.");
            else
            {
                var next = progress with { ReadPages = progress.ReadPages | (1UL << index) };
                playerProgress.Current = next;
                playerProgress.Dirty |= next != progress;
                message = new(request, null, next, await FlushProgressAsync().ConfigureAwait(false));
            }
        }
        finally { _profileGate.Release(); }
        events.Publish(message);
    }

    private async Task<string?> FlushProgressAsync()
    {
        if (playerProgress.ReadError != null || !playerProgress.Dirty) return playerProgress.ReadError;
        try
        {
            if (playerProgress.Directory is { } root)
            {
                Directory.CreateDirectory(root);
                string path = Path.Combine(root, "progress.json");
                await using (var stream = File.Create(path + ".tmp"))
                {
                    await JsonSerializer.SerializeAsync(stream, playerProgress.Current).ConfigureAwait(false);
                    stream.Flush(flushToDisk: true);
                }
                File.Move(path + ".tmp", path, true);
            }
            playerProgress.Dirty = false;
            return null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException)
        {
            return $"Could not save player progress. {e.Message}";
        }
    }

    private static PlayerProgress AddRanking(PlayerProgress progress, RankingEntry entry)
    {
        var table = progress.Rankings.Append(entry).OrderBy(e => e.CustomSeed != null)
            .ThenByDescending(e => e.Score).ToList();
        // 最末一名始终给新纪录留位。
        if (table.Count > PlayerProgress.TableSize)
            table.RemoveAt(table[^1].Id == entry.Id ? table.Count - 2 : table.Count - 1);
        return progress with
        {
            Rankings = [.. table], LastGame = entry.Id,
            Games = progress.Games + (entry.CustomSeed == null && progress.Games < int.MaxValue ? 1 : 0),
            Wins = progress.Wins + (entry.Won && entry.CustomSeed == null && progress.Wins < int.MaxValue ? 1 : 0)
        };
    }

    private static IEnumerable<RankedItem> RankedItems(HeroState hero)
    {
        var bag = hero.Belongings;
        foreach (var equipped in new[] { bag.EquippedWeapon, bag.EquippedArmor, bag.EquippedArtifact1,
                     bag.EquippedArtifact2, bag.EquippedRing1, bag.EquippedRing2 })
            if (equipped != null) yield return new(equipped.DefinitionId, equipped.Level, equipped.Quantity, 0);
        for (int i = 0; i < HeroQuickSlotsState.SlotCount; i++)
        {
            var slot = bag.QuickSlots.GetSlot(i);
            if (slot.Kind == QuickSlotBindingKind.Waterskin && hero.WaterskinBag == null)
                yield return new(ItemDefinitionId.Waterskin, 0, hero.DewCharges, i + 1);
            if (slot.Kind == QuickSlotBindingKind.Item && bag.FindOwnedAnywhere(slot.ItemId) is { } item)
                yield return new(item.DefinitionId, item.Level, item.Quantity, i + 1);
        }
    }

    private RankingEntry CaptureRanking(RunId id, HeroState hero)
    {
        var floors = dungeonModel.CaptureFloors();
        int depth = floors.Max(f => f.Depth);
        int progress = (int)Math.Min(50000L, hero.Level * 65L * depth);
        int treasure = RankingScore.Treasure(hero);
        var regular = floors.Where(f => !f.IsBossFloor && f.FloorId.Branch == 0).ToArray();
        int exploration = regular.Sum(f => RankingScore.Exploration(f, hero.KeyRing, regular.Length));
        int boss = floors.Sum(f => Math.Max(0, f.Battle?.Score(f.BossDefeated) ?? 0));
        int quest = hero.GhostQuestCompleted ? Math.Max(0, hero.Quests.Hunt?.Score ?? 0) : 0;
        var m = hero.Milestones;
        var talents = new WarriorState { Ranks = hero.Warrior.Ranks, Replacements = hero.Warrior.Replacements,
            InspiredTiers = hero.Warrior.InspiredTiers };
        var details = new RankingDetails(hero.Strength, hero.EffectiveStrength, (long)simModel.Now,
            m.EnemiesSlain, m.FoodEaten, m.ItemsCrafted, !m.TracksTotals, hero.IncompleteGoldHistory,
            m.Badges, talents, [.. RankedItems(hero)]);
        return new(id.Value, DateOnly.FromDateTime(DateTime.Now), hero.HeroClassId, hero.Level, depth,
            hero.GoldCollected, dungeonModel.TurnCount, randomModel.RootSeed!.Value, hero.CustomSeed,
            dungeonModel.DeathCauseZh ?? "", progress, treasure, exploration, boss, quest, hero.Quests.Amulet == AmuletStage.Won, details);
    }
}
