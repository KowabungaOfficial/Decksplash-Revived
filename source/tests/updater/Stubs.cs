// Stand-ins for the bits of Unity and of the rest of the mod that Updater.cs and MusicPack.cs use.
using System;
using System.Collections.Generic;
using System.Linq;

namespace UnityEngine
{
    public static class Time { public static float realtimeSinceStartup { get; set; } }
    public static class Mathf
    {
        public static int FloorToInt(float f) { return (int)Math.Floor(f); }
        public static int RoundToInt(float f) { return (int)Math.Round(f); }
        public static int Clamp(int v, int a, int b) { return v < a ? a : v > b ? b : v; }
        public static float Clamp(float v, float a, float b) { return v < a ? a : v > b ? b : v; }
    }
    public struct Vector2
    {
        public float x, y;
        public Vector2(float x, float y) { this.x = x; this.y = y; }
        public static Vector2 operator +(Vector2 a, Vector2 b) { return new Vector2(a.x + b.x, a.y + b.y); }
    }
    public struct Vector3 { public float x, y, z; public static Vector3 one { get { return new Vector3 { x = 1, y = 1, z = 1 }; } } }
    public static class Application
    {
        public static string dataPath = "/tmp/stand-in/Decksplash_Data";
        public static readonly List<string> Opened = new List<string>();
        public static bool QuitCalled;
        public static void OpenURL(string u) { Opened.Add(u); }
        public static void Quit() { QuitCalled = true; }
    }
    public class Object
    {
        public string name;
        public bool Destroyed;
        public static implicit operator bool(Object o) { return !ReferenceEquals(o, null) && !o.Destroyed; }
        public static void Destroy(Object o) { if (!ReferenceEquals(o, null)) o.Destroyed = true; }
        public static GameObject Instantiate(GameObject original, Transform parent, bool worldPositionStays)
        {
            GameObject c = original.CloneTree();
            c.transform.SetParent(parent, worldPositionStays);
            return c;
        }
    }
    public class GameObject : Object
    {
        public int layer;
        public bool activeSelf = true;
        public readonly List<Component> Components = new List<Component>();
        public Transform transform;
        public GameObject(string n, params Type[] comps)
        {
            name = n;
            transform = comps.Contains(typeof(RectTransform)) ? new RectTransform() : new Transform();
            transform.gameObject = this;
            Components.Add(transform);
        }
        public void SetActive(bool on) { activeSelf = on; }
        public T AddComponent<T>() where T : Component, new() { T c = new T(); c.gameObject = this; Components.Add(c); return c; }
        public T GetComponent<T>() where T : Component { return Components.OfType<T>().FirstOrDefault(); }
        public T GetComponentInChildren<T>(bool includeInactive) where T : Component { return transform.GetComponentInChildren<T>(includeInactive); }
        public GameObject CloneTree()
        {
            GameObject g = new GameObject(name, typeof(RectTransform)) { layer = layer, activeSelf = activeSelf };
            foreach (Component c in Components)
            {
                if (c is UnityEngine.UI.Button) g.AddComponent<UnityEngine.UI.Button>();
                else if (c is UnityEngine.UI.Text) g.AddComponent<UnityEngine.UI.Text>().text = ((UnityEngine.UI.Text)c).text;
            }
            foreach (Transform ch in transform.Children) ch.gameObject.CloneTree().transform.SetParent(g.transform, false);
            return g;
        }
    }
    public class Component : Object
    {
        public GameObject gameObject;
        public Transform transform { get { return gameObject.transform; } }
        public T GetComponent<T>() where T : Component { return gameObject.GetComponent<T>(); }
        public T GetComponentInChildren<T>(bool includeInactive) where T : Component
        {
            T c = GetComponent<T>();
            if (c != null) return c;
            foreach (Transform ch in transform.Children) { T x = ch.GetComponentInChildren<T>(includeInactive); if (x != null) return x; }
            return null;
        }
    }
    public class Transform : Component
    {
        public Transform parent;
        public readonly List<Transform> Children = new List<Transform>();
        public Vector3 localScale;
        public void SetParent(Transform p, bool worldPositionStays)
        {
            if (parent != null) parent.Children.Remove(this);
            parent = p;
            if (p != null) p.Children.Add(this);
        }
        public Transform Find(string n) { return Children.FirstOrDefault(c => c.gameObject.name == n && !c.gameObject.Destroyed); }
    }
    public class RectTransform : Transform { public Vector2 anchorMin, anchorMax, pivot, sizeDelta, anchoredPosition; }
}

namespace UnityEngine.Events
{
    public delegate void UnityAction();
    public enum UnityEventCallState { Off, EditorAndRuntime, RuntimeOnly }
    public class UnityEvent
    {
        readonly List<UnityAction> _l = new List<UnityAction>();
        public void AddListener(UnityAction a) { _l.Add(a); }
        public void RemoveAllListeners() { _l.Clear(); }
        public int GetPersistentEventCount() { return 0; }
        public void SetPersistentListenerState(int i, UnityEventCallState s) { }
        public void Invoke() { foreach (UnityAction a in _l.ToArray()) a(); }
    }
}

namespace UnityEngine.UI
{
    public class Button : Component
    {
        public class ButtonClickedEvent : UnityEngine.Events.UnityEvent { }
        public ButtonClickedEvent onClick = new ButtonClickedEvent();
        public bool interactable = true;
    }
    public class Text : Component { public string text = ""; }
}

namespace DeckSplashRevival
{
    public static class Log
    {
        public static readonly List<string> Lines = new List<string>();
        public static void Info(string m) { Lines.Add(m); Console.WriteLine("   [log] " + m); }
        public static void Warn(string m) { Lines.Add(m); Console.WriteLine("   [warn] " + m); }
        public static void Exception(string w, Exception e) { Lines.Add(w + ": " + e); Console.WriteLine("   [error] " + w + ": " + e); }
    }
    public static class Util { public static bool Blank(string s) { return s == null || s.Trim().Length == 0; } }
    public static class Runtime { public static string Version = "1.9.17"; }
    public static class TestDriver { public static bool Active; }
    public static class MusicLibrary
    {
        public static string Folder = "/tmp/stand-in/Music";
        public static int Scans;
        public static void Scan(bool force) { Scans++; }
    }
    public static class Config
    {
        public static bool CheckForUpdates = true;
        public static void EnsureLoaded() { }
        // copied from Core.cs
        public static bool OlderThan(string a, string b)
        {
            int[] x = VersionParts(a), y = VersionParts(b);
            if (x == null) return true;
            if (y == null) return false;
            for (int i = 0; i < Math.Max(x.Length, y.Length); i++)
            {
                int p = i < x.Length ? x[i] : 0, q = i < y.Length ? y[i] : 0;
                if (p != q) return p < q;
            }
            return false;
        }
        static int[] VersionParts(string v)
        {
            if (Util.Blank(v)) return null;
            string[] parts = v.Trim().Split('.');
            int[] r = new int[parts.Length];
            for (int i = 0; i < parts.Length; i++) if (!int.TryParse(parts[i], out r[i])) return null;
            return r;
        }
    }
}
