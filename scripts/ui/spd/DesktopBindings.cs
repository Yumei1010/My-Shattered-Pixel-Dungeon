// SPD 4.0.3 (0fbf411d), SPDAction and WndKeyBindings. GPL-3.0-or-later.
// Pixel Dungeon © 2012–2015 Oleg Dolya, Shattered Pixel Dungeon © 2014–2026 Evan Debenham.
using Godot;
using static MyShatteredPixelDungeon.scripts.ui.spd.MenuWidgets;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

internal static class DesktopBindings
{
    internal const string Prefix = "windows.wndkeybindings.";
    internal sealed record Binding(string Id, Key Target, params Key[] Initial)
    {
        public string Caption => Id switch
        {
            "quickslot_7" => T(Prefix + "quickslot_6").Replace("6", "7"),
            "ranged" => Local("远程瞄准", "遠程瞄準", "Ranged aim"),
            _ => T(Prefix + Id)
        };
    }

    // Target 是现有手势处理器的动作标识。物理键在入口只映射一次，按下、松开走同一条路径。
    internal static readonly Binding[] Actions =
    [
        new("back", Key.Escape, Key.Escape, Key.Backspace),
        new("n", Key.W, Key.W, Key.Up, Key.Kp8),
        new("w", Key.A, Key.A, Key.Left, Key.Kp4),
        new("s", Key.S, Key.S, Key.Down, Key.Kp2),
        new("e", Key.D, Key.D, Key.Right, Key.Kp6),
        new("nw", Key.Kp7, Key.Kp7), new("ne", Key.Kp9, Key.Kp9),
        new("sw", Key.Kp1, Key.Kp1), new("se", Key.Kp3, Key.Kp3),
        new("wait_or_pickup", Key.Space, Key.Space, Key.Kp5),
        new("inventory", Key.F, Key.F, Key.I),
        .. Enumerable.Range(0, 6).Select(i => new Binding("quickslot_" + (i + 1), Key.Key1 + i, Key.Key1 + i)),
        .. Enumerable.Range(0, 5).Select(i => new Binding("bag_" + (i + 1), Key.F1 + i, Key.F1 + i)),
        new("examine", Key.E, Key.E), new("rest", Key.Z, Key.Z),
        new("tag_attack", Key.Q, Key.Q), new("cycle", Key.Tab, Key.Tab),
        new("tag_action", Key.X, Key.X), new("tag_loot", Key.C, Key.C, Key.Enter, Key.KpEnter),
        new("tag_resume", Key.R, Key.R), new("hero_info", Key.H, Key.H), new("journal", Key.J, Key.J),
        new("zoom_in", Key.Equal, Key.Plus, Key.Equal, Key.KpAdd),
        new("zoom_out", Key.Minus, Key.Minus, Key.KpSubtract),
        new("quickslot_7", Key.Key7, Key.Key7), new("ranged", Key.T, Key.T),
        new("wait", Key.F13), new("menu", Key.F14), new("tag_danger", Key.F15)
    ];

    private static Dictionary<string, Key[]> _active = Defaults();
    private static Dictionary<Key, Key> _actions = Index(_active);

    internal static Dictionary<string, Key[]> Defaults() => Actions.ToDictionary(b => b.Id, b => b.Initial.ToArray());
    internal static Dictionary<string, Key[]> Copy() => _active.ToDictionary(kv => kv.Key, kv => kv.Value.ToArray());

    private static Dictionary<Key, Key> Index(Dictionary<string, Key[]> map)
    {
        var result = new Dictionary<Key, Key>();
        foreach (var b in Actions)
            foreach (var key in map[b.Id])
                result.Add(key, b.Target);
        return result;
    }

    internal static bool Load(Dictionary<string, Key[]>? bindings)
    {
        var valid = bindings != null && Actions.All(b => bindings.TryGetValue(b.Id, out var keys) &&
            keys is { Length: <= 3 } && keys.All(IsAssignable));
        var candidate = valid ? Actions.ToDictionary(b => b.Id, b => bindings![b.Id].ToArray()) : Defaults();
        var keys = candidate.Values.SelectMany(x => x).ToArray();
        if (keys.Distinct().Count() != keys.Length)
        {
            candidate = Defaults();
            valid = false;
        }
        _active = candidate;
        _actions = Index(candidate);
        return valid || bindings == null;
    }

    internal static bool IsAssignable(Key key) => key != Key.None && key != Key.Unknown && Enum.IsDefined(key);
    internal static Key Resolve(Key key) => _actions.GetValueOrDefault(key);
    internal static string Label(Key key) => key switch
    {
        Key.None => T(Prefix + "none"),
        Key.Backspace => "Bksp", Key.Escape => "Escape",
        >= Key.Kp0 and <= Key.Kp9 => "KP " + ((int)key - (int)Key.Kp0),
        _ => OS.GetKeycodeString(key)
    };

    internal static string First(string id) => Label(_active[id].FirstOrDefault());
    internal static string Hint(string id) => _active[id].Length == 0 ? "" : " (" + First(id) + ")";

    internal static void Change(Dictionary<string, Key[]> draft, string action, int slot, Key key)
    {
        if (key != Key.None)
        {
            var owner = draft.FirstOrDefault(kv => kv.Value.Contains(key)).Key;
            if (owner == action) return;
            if (owner != null) draft[owner] = [.. draft[owner].Where(k => k != key)];
        }
        var list = draft[action].ToList();
        if (slot < list.Count) list.RemoveAt(slot);
        if (key != Key.None) list.Insert(Math.Min(list.Count, slot), key);
        draft[action] = [.. list];
    }
}
