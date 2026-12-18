using MyShatteredPixelDungeon.scripts.model.dungeon;
using MyShatteredPixelDungeon.scripts.world.generation;
using MyShatteredPixelDungeon.scripts.world.items;
using static MyShatteredPixelDungeon.scripts.world.items.ItemDefinitionId;

namespace MyShatteredPixelDungeon.scripts.persistence;

public static partial class RunSaveCodec
{
    // 背包、装备、未开宝箱和散落物共用。先查子物品类别，坏档不能在玫瑰中递归嵌套玫瑰。
    private static bool ValidateArtifact(ItemDefinition def, int level, int charge, int cap, float partial,
        ArtifactState? state, ItemInstanceSaveDto? weapon, ItemInstanceSaveDto? armor, HashSet<int> ids, ref int maxId,
        out ItemInstance? ghostWeapon, out ItemInstance? ghostArmor)
    {
        ghostWeapon = ghostArmor = null;
        string id = def.Id;
        if (id != DriedRose && (weapon != null || armor != null)) return false;
        if (def.Category != ItemCategory.Artifact)
            return state == null && (def.Category != ItemCategory.ArtifactMaterial || level == 0 && charge == 0 && cap == 0 && partial == 0);
        if (state == null || level < 0 || level > ArtifactRules.LevelCap(id) || cap != ArtifactRules.Capacity(id, level) ||
            charge < 0 || charge > 1000000 || id is not (EtherealChains or AlchemistsToolkit) && charge > cap ||
            id != EtherealChains && (partial > 1 || partial == 1 && id is not (DriedRose or MasterThievesArmband)) ||
            charge == cap && partial != 0 && id is not (EtherealChains or AlchemistsToolkit or SandalsOfNature) ||
            state.Exp != 0 && id is AlchemistsToolkit or ChaliceOfBlood or DriedRose or SandalsOfNature or TimekeepersHourglass or UnstableSpellbook ||
            state.Exp is < 0 or > 1000000 || !float.IsFinite(state.Timer) || state.Timer < 0 ||
            state.Active && (id is not (CloakOfShadows or TimekeepersHourglass) || charge == 0 && state.Timer == 0) ||
            state.Timer > (id switch { AlchemistsToolkit => 101, CloakOfShadows => 4, TimekeepersHourglass => 2, _ => 0 }) ||
            !state.Active && state.Timer > 0 && id != AlchemistsToolkit ||
            !state.DelayedPresses.IsDefaultOrEmpty && (!state.Active || id != TimekeepersHourglass) ||
            (state.Warning || !state.Awareness.IsDefaultOrEmpty) && id != TalismanOfForesight ||
            (id == UnstableSpellbook ? !SpellbookRules.ValidPages(state.Pages, level) : state.Pages != null))
            return false;
        if (id == SandalsOfNature)
        {
            if (state.FedSeeds is < 0 or >= 4096 || level == 3 && state.FedSeeds != 0 ||
                System.Numerics.BitOperations.PopCount((uint)state.FedSeeds) >= 3 + level * 2 ||
                state.Seed != null && !ItemCatalog.AllSeedIds.Contains(state.Seed) ||
                state.FedSeeds != 0 && (state.Seed == null || (state.FedSeeds & ArtifactRules.SeedBit(state.Seed)) == 0))
                return false;
        }
        else if (state.Seed != null || state.FedSeeds != 0) return false;
        if (id == HornOfPlenty && (state.Exp >= 300 || level == 10 && state.Exp != 0)) return false;
        return ValidateOutfit(weapon, ItemCategory.Weapon, level, ids, ref maxId, out ghostWeapon) &&
               ValidateOutfit(armor, ItemCategory.Armor, level, ids, ref maxId, out ghostArmor);
    }

    private static bool ValidateOutfit(ItemInstanceSaveDto? dto, ItemCategory category, int level, HashSet<int> ids,
        ref int maxId, out ItemInstance? item)
    {
        item = null;
        return dto == null || ItemCatalog.TryGet(dto.DefinitionId, out var def) && def.Category == category &&
            TryValidateItemInstance(dto, ids, ref maxId, out item, out _) &&
            GhostEquipmentRules.CanWear(item!, level);
    }

    private static bool ValidArtifacts(HeroState hero, IEnumerable<FloorRuntimeState> floors, FloorRuntimeState current,
        int nextId, HashSet<int> liveIds)
    {
        var bag = hero.Belongings;
        if (hero.AlchemyEnergy < 0 || hero.ToolkitId != 0 && (hero.PendingPotion != null || hero.PendingScroll != null ||
            hero.PendingResurrection || hero.MagicImmune || bag.Artifact(AlchemistsToolkit) is not { Cursed: false, Artifact.Timer: 0 } toolkit ||
            hero.ToolkitId != toolkit.ItemId)) return false;
        HashSet<int> reserved = [];
        foreach (var (id, allocated) in bag.ArtifactIds)
            if (!ItemCatalog.TryGet(id, out var def) || def.Category != ItemCategory.Artifact || allocated <= 0 ||
                allocated >= nextId || !reserved.Add(allocated))
                return false;
        HashSet<string> seen = new(StringComparer.Ordinal);
        bool Check(string id, int instanceId, ArtifactState? state, bool owned = false)
        {
            if (state == null) return true;
            if (!seen.Add(id) || !bag.CanClaimArtifact(id, instanceId) || owned && !bag.ArtifactIds.ContainsKey(id)) return false;
            reserved.Remove(instanceId);
            var worn = bag.Artifact(id);
            if (worn == null && (state.Active || state.Timer != 0 || state.Warning || !state.Awareness.IsDefaultOrEmpty)) return false;
            if (!state.DelayedPresses.IsDefaultOrEmpty && (state.DelayedPresses.Any(c => !current.Size.IsInteriorCell(c)) ||
                state.DelayedPresses.Distinct().Count() != state.DelayedPresses.Length)) return false;
            if (!state.Awareness.IsDefaultOrEmpty && state.Awareness.Any(a => a == null || a.Actor < 0 || a.Turns is < 1 or > 25 ||
                !floors.Any(f => f.Depth == a.Depth && f.Size.IsInteriorCell(a.Cell)))) return false;
            return true;
        }

        foreach (var item in bag.EnumerateAllOwned())
            if (!Check(item.DefinitionId, item.ItemId, item.Artifact, true)) return false;
        int ghosts = 0;
        foreach (var floor in floors)
        {
            if (floor.KeyWalls.Keys.Any(c => floor.Plants.ContainsKey(c) || floor.Wells.ContainsKey(c))) return false;
            ghosts += floor.Mobs.Values.Count(m => m.Kind == MobKind.GhostHero && m.IsAlive);
            foreach (var (id, instanceId, state) in floor.EnumerateArtifacts())
                if (!Check(id, instanceId, state)) return false;
        }
        return ghosts <= 1 && !reserved.Overlaps(liveIds);
    }
}
