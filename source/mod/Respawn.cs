// Decksplash Revived 1.9.26 - the small button on the left of every controller (Create / Share on PlayStation, Back /
// View on Xbox, - on Switch) takes you back to spawn, everywhere: online, offline against bots, split-screen and Free
// Skate. The pause button (Options / Start / Menu) only opens the pause menu.
// The game had Reset Position (its "back to spawn") on Back and on the PlayStation's Options button, so on a
// PlayStation pad pausing also put you back at spawn, and Create did nothing in a match. In Free Skate the game used
// the same small button to restart the level (back to "press A to start"); from a controller it now respawns instead.
using System;
using System.Collections.Generic;
using System.Reflection;
using InControl;
using Bossa.Skateyboard;
using Bossa.Skateyboard.Controllers;

namespace DeckSplashRevival
{
    public static class RespawnButton
    {
        public const string ActionName = "Reset Position";
        /// <summary>The buttons that take you back to spawn: the left small button under each pad's own name.</summary>
        public static readonly InputControlType[] Respawn = { InputControlType.Back, InputControlType.Share, InputControlType.View, InputControlType.Select };
        /// <summary>The pause buttons: never back to spawn.</summary>
        public static readonly InputControlType[] PauseOnly = { InputControlType.Options, InputControlType.Start, InputControlType.Menu, InputControlType.Pause, InputControlType.Command };

        static readonly object Marker = new object();
        static readonly Dictionary<Type, FieldInfo[]> _actionFields = new Dictionary<Type, FieldInfo[]>();
        static FieldInfo _triggerField;
        static Func<SkateboardPhysicsControl, UnityPlayerController> _inputController;
        static PropertyInfo _boundTo;

        /// <summary>The action a binding belongs to (InControl keeps one it is taking off until its next update).</summary>
        static PlayerAction BoundTo(BindingSource b)
        {
            if (_boundTo == null) _boundTo = typeof(BindingSource).GetProperty("BoundTo", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            return _boundTo.GetValue(b, null) as PlayerAction;
        }
        static bool _logged, _failed;
        /// <summary>How many sets of controls were changed (self-test).</summary>
        public static int Fixed;

        /// <summary>SkateboardPhysicsControl.UpdateInput (prefix): the skater's Reset Position, fixed once per set of controls
        /// (the game makes a new set after the pause menu and loads the player's saved bindings into it).</summary>
        public static void BeforeSkaterInput(object physics)
        {
            if (_failed) return;
            try
            {
                SkateboardPhysicsControl p = physics as SkateboardPhysicsControl;
                if (p == null) return;
                if (_inputController == null)
                    _inputController = (Func<SkateboardPhysicsControl, UnityPlayerController>)Delegate.CreateDelegate(typeof(Func<SkateboardPhysicsControl, UnityPlayerController>), null,
                        typeof(SkateboardPhysicsControl).GetProperty("InputController", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).GetGetMethod(true));
                UnityPlayerController ctrl = _inputController(p);
                if (ctrl == null) return;
                foreach (PlayerAction a in ActionsOf(ctrl, ActionName))
                    if (a.UserData != Marker) Apply(a);
            }
            catch (Exception e) { _failed = true; Log.Exception("respawn button", e); }
        }

        /// <summary>The InControl actions behind one of the controller's named actions (none for a bot's).</summary>
        public static List<PlayerAction> ActionsOf(UnityPlayerController ctrl, string name)
        {
            List<PlayerAction> list = new List<PlayerAction>();
            object action = null;
            foreach (var kv in ctrl.Actions) if (kv.Key == name) { action = kv.Value; break; }
            if (action == null) return list;
            if (_triggerField == null) _triggerField = typeof(UnityPlayerControllerAction).GetField("_controlTrigger", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            object trigger = _triggerField != null ? _triggerField.GetValue(action) : null;
            if (trigger == null) return list;
            FieldInfo[] fields;
            Type t = trigger.GetType();
            if (!_actionFields.TryGetValue(t, out fields))
            {
                List<FieldInfo> f = new List<FieldInfo>();
                for (Type x = t; x != null && x != typeof(object); x = x.BaseType)
                    foreach (FieldInfo fi in x.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                        if (typeof(PlayerAction).IsAssignableFrom(fi.FieldType)) f.Add(fi);
                _actionFields[t] = fields = f.ToArray();
            }
            foreach (FieldInfo fi in fields) { PlayerAction a = fi.GetValue(trigger) as PlayerAction; if (a != null) list.Add(a); }
            return list;
        }

        public static void Apply(PlayerAction a)
        {
            int removed = 0, added = 0;
            foreach (BindingSource b in new List<BindingSource>(a.UnfilteredBindings))
            {
                DeviceBindingSource d = b as DeviceBindingSource;
                if (d != null && Array.IndexOf(PauseOnly, d.Control) >= 0 && BoundTo(d) == a) { a.RemoveBinding(d); removed++; }
            }
            foreach (InputControlType t in Respawn)
            {
                if (!Has(a, t) && a.AddBinding(new DeviceBindingSource(t))) added++;
            }
            a.UserData = Marker;
            Fixed++;
            if (!_logged)
            {
                _logged = true;
                Log.Info("Back to spawn: the left small button of every pad (Back / View / Share / Create / -), not the pause button (" + removed + " pause binding(s) taken off, " + added + " added)");
            }
        }

        /// <summary>True if the action takes you back to spawn with this button (self-test).</summary>
        public static bool Has(PlayerAction a, InputControlType t)
        {
            if (a == null) return false;
            foreach (BindingSource b in a.UnfilteredBindings) { DeviceBindingSource d = b as DeviceBindingSource; if (d != null && d.Control == t && BoundTo(d) == a) return true; }
            return false;
        }

        // ---------------- Free Skate / tutorials: that button no longer restarts the level from a controller ----------------
        sealed class NeverActions : PlayerActionSet
        {
            public readonly PlayerAction Never;
            public NeverActions() { Never = CreatePlayerAction("DSR never pressed"); }
        }
        static NeverActions _never;

        /// <summary>SinglePlayerState.Update reads the menu's Back action to restart the level: from a controller it gets
        /// an action that is never pressed (the button respawns instead); the keyboard's key still restarts.</summary>
        public static object SinglePlayerBack(object setObj)
        {
            MainMenuInputBindings.MainMenuInputActionSet set = setObj as MainMenuInputBindings.MainMenuInputActionSet;
            PlayerAction back = set != null ? set.Back : null;
            try
            {
                if (back == null || back.LastInputType == BindingSourceType.DeviceBindingSource)
                {
                    if (_never == null) _never = new NeverActions();
                    return _never.Never;
                }
            }
            catch (Exception e) { Log.Exception("free skate restart button", e); }
            return back;
        }
    }
}
