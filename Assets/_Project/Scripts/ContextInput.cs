using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Context-sensitive shared buttons. Several actions may be bound to the same key; when one is pressed,
/// only the highest-priority action whose context is currently relevant gets it. Example defaults:
/// R = revive when a downed ally is near, otherwise reload; right mouse = zoom for the rifle,
/// lock-on for characters without one. Owners register "is this action useful right now" predicates.
/// </summary>
public static class ContextInput
{
    // High → low. Popups first, then situational actions, then always-available ones.
    static readonly string[] Priority =
    {
        "Choice1", "Choice2", "Choice3", "Interact", "Rally", "RankUp", "Reload", "Aim",
        "SkillQ", "SkillE", "SkillC", "Ultimate", "LockOn", "LockSwitch", "Dash", "Attack",
    };

    static readonly Dictionary<string, Func<bool>> Relevant = new();
    static Dictionary<string, HashSet<string>> _pathsByAction; // effective paths per action (cached)

    /// <summary>Owner: declare when an action is useful. Unregistered actions never block others.</summary>
    public static void Register(string action, Func<bool> relevant) => Relevant[action] = relevant;

    public static void Unregister(string action) => Relevant.Remove(action);

    /// <summary>Call after bindings change (rebinding menu).</summary>
    public static void Invalidate() => _pathsByAction = null;

    /// <summary>Set while a menu (connect/lobby) is up: gameplay buttons are ignored, movement still works.</summary>
    public static bool Suspended { get; set; }

    public static bool Pressed(InputAction action) => !Suspended && action != null && action.WasPressedThisFrame() && Owns(action);

    public static bool Held(InputAction action) => !Suspended && action != null && action.IsPressed() && Owns(action);

    /// <summary>
    /// True unless a higher-priority action that is relevant right now shares the control that is
    /// driving this action.
    /// </summary>
    public static bool Owns(InputAction action)
    {
        var control = action.activeControl;
        if (control == null) return true;
        string name = action.name;
        int rank = Array.IndexOf(Priority, name);
        if (rank <= 0) return true;

        var paths = Paths();
        for (int i = 0; i < rank; i++)
        {
            string other = Priority[i];
            if (!Relevant.TryGetValue(other, out var isRelevant) || !isRelevant()) continue;
            if (!paths.TryGetValue(other, out var otherPaths)) continue;
            foreach (var path in otherPaths)
                if (InputControlPath.Matches(path, control)) return false;
        }
        return true;
    }

    static Dictionary<string, HashSet<string>> Paths()
    {
        if (_pathsByAction != null) return _pathsByAction;
        _pathsByAction = new Dictionary<string, HashSet<string>>();
        var map = InputSystem.actions?.FindActionMap("Player");
        if (map == null) return _pathsByAction;
        foreach (var a in map.actions)
        {
            var set = new HashSet<string>();
            foreach (var b in a.bindings)
                if (!b.isComposite && !string.IsNullOrEmpty(b.effectivePath)) set.Add(b.effectivePath);
            _pathsByAction[a.name] = set;
        }
        return _pathsByAction;
    }
}
