// Functional Unity runtime shim for the headless QA suite.
// It is NOT a rendering engine: it implements exactly the engine behaviour the hotel
// scripts depend on - object lifecycle (Awake/OnEnable/Start/Update/OnDestroy),
// coroutines driven by a virtual clock, Instantiate cloning and Destroy.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace UnityEngine
{
    public class Object
    {
        internal static readonly List<GameObject> AllObjects = new List<GameObject>();
        internal bool _destroyed;
        private int _instanceId = ++_nextId;
        private static int _nextId;

        public string name { get; set; } = string.Empty;
        public int GetInstanceID() => _instanceId;
        public override string ToString() => name;

        public static void Destroy(Object obj) => UnityRuntime.Destroy(obj);
        public static void Destroy(Object obj, float t) => UnityRuntime.Destroy(obj);
        public static void DestroyImmediate(Object obj) => UnityRuntime.DestroyNow(obj);
        public static void DontDestroyOnLoad(Object target) { }

        public static T Instantiate<T>(T original) where T : Object
            => (T)UnityRuntime.InstantiateObject(original, null, null);

        public static T Instantiate<T>(T original, Vector3 position, Quaternion rotation) where T : Object
            => (T)UnityRuntime.InstantiateObject(original, position, rotation);

        public static T Instantiate<T>(T original, Transform parent) where T : Object
            => (T)UnityRuntime.InstantiateObject(original, null, null);

        public static T FindObjectOfType<T>() where T : Object
            => AllObjects.Where(go => go.activeInHierarchy && !go._destroyed)
                         .SelectMany(go => go._components)
                         .OfType<T>()
                         .FirstOrDefault();

        public static T FindFirstObjectByType<T>() where T : Object => FindObjectOfType<T>();

        public static T[] FindObjectsOfType<T>() where T : Object
            => AllObjects.Where(go => go.activeInHierarchy && !go._destroyed)
                         .SelectMany(go => go._components)
                         .OfType<T>()
                         .ToArray();

        public static bool operator ==(Object a, Object b)
        {
            bool aNull = ReferenceEquals(a, null) || a._destroyed;
            bool bNull = ReferenceEquals(b, null) || b._destroyed;
            if (aNull || bNull) return aNull && bNull;
            return ReferenceEquals(a, b);
        }

        public static bool operator !=(Object a, Object b) => !(a == b);

        public static implicit operator bool(Object o) => !(o == null);

        public override bool Equals(object other) => ReferenceEquals(this, other);
        public override int GetHashCode() => _instanceId;
    }

    public class Component : Object
    {
        internal GameObject _go;

        public GameObject gameObject => _go;
        public Transform transform => _go != null ? _go.transform : null;
        public string tag { get => _go != null ? _go.tag : string.Empty; set { if (_go != null) _go.tag = value; } }

        public T GetComponent<T>() => _go != null ? _go.GetComponent<T>() : default;
        public Component GetComponent(Type type) => _go != null ? _go.GetComponent(type) : null;

        public T GetComponentInChildren<T>() => GetComponentInChildren<T>(false);

        public T GetComponentInChildren<T>(bool includeInactive)
        {
            foreach (GameObject go in EnumerateHierarchy(transform, includeInactive))
            {
                T found = go.GetComponent<T>();
                if (found != null) return found;
            }

            return default;
        }

        public T GetComponentInParent<T>()
        {
            for (Transform t = transform; t != null; t = t.parent)
            {
                T found = t.gameObject.GetComponent<T>();
                if (found != null) return found;
            }

            return default;
        }

        public T[] GetComponentsInChildren<T>() => GetComponentsInChildren<T>(false);

        public T[] GetComponentsInChildren<T>(bool includeInactive)
        {
            List<T> results = new List<T>();
            foreach (GameObject go in EnumerateHierarchy(transform, includeInactive))
            {
                results.AddRange(go.GetComponents<T>());
            }

            return results.ToArray();
        }

        public T[] GetComponents<T>() => _go != null ? _go.GetComponents<T>() : Array.Empty<T>();

        public bool TryGetComponent<T>(out T component)
        {
            component = GetComponent<T>();
            return component != null;
        }

        public bool CompareTag(string other) => tag == other;

        private static IEnumerable<GameObject> EnumerateHierarchy(Transform root, bool includeInactive)
        {
            if (root == null) yield break;
            if (includeInactive || root.gameObject.activeInHierarchy) yield return root.gameObject;

            foreach (Transform child in root.Children)
            {
                foreach (GameObject go in EnumerateHierarchy(child, includeInactive))
                {
                    yield return go;
                }
            }
        }
    }

    public class Behaviour : Component
    {
        public bool enabled { get; set; } = true;
        public bool isActiveAndEnabled => enabled && _go != null && _go.activeInHierarchy && !_destroyed;
    }

    public class MonoBehaviour : Behaviour
    {
        internal bool _awakeCalled;
        internal bool _startCalled;
        internal bool _enabledCalled;

        public Coroutine StartCoroutine(IEnumerator routine) => UnityRuntime.StartCoroutine(this, routine);

        public Coroutine StartCoroutine(string methodName)
        {
            MethodInfo m = GetType().GetMethod(methodName, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            return m == null ? null : StartCoroutine((IEnumerator)m.Invoke(this, null));
        }

        public void StopCoroutine(Coroutine routine) => UnityRuntime.StopCoroutine(routine);
        public void StopCoroutine(IEnumerator routine) => UnityRuntime.StopAllCoroutines(this);
        public void StopAllCoroutines() => UnityRuntime.StopAllCoroutines(this);
        public void Invoke(string methodName, float time) { }
        public void CancelInvoke() { }
        public bool IsInvoking() => false;
        public static void print(object message) => Debug.Log(message);
    }

    public sealed class GameObject : Object
    {
        internal readonly List<Component> _components = new List<Component>();
        private readonly List<Transform> _pendingChildren = new List<Transform>();
        private bool _activeSelf = true;

        public GameObject() : this("GameObject") { }

        public GameObject(string name)
        {
            this.name = name;
            Transform t = new Transform();
            t._go = this;
            t.name = name;
            _components.Add(t);
            AllObjects.Add(this);
        }

        public GameObject(string name, params Type[] components) : this(name)
        {
            foreach (Type type in components)
            {
                AddComponent(type);
            }
        }

        public Transform transform => (Transform)_components[0];

        public bool activeSelf => _activeSelf;

        public bool activeInHierarchy
        {
            get
            {
                if (_destroyed || !_activeSelf) return false;
                Transform parent = transform.parent;
                return parent == null || parent.gameObject.activeInHierarchy;
            }
        }

        public int layer { get; set; }
        public string tag { get; set; } = "Untagged";
        public SceneManagement.Scene scene => default;

        public void SetActive(bool value)
        {
            if (_activeSelf == value) return;
            _activeSelf = value;

            if (value)
            {
                UnityRuntime.ActivateHierarchy(this);
            }
            else
            {
                UnityRuntime.DeactivateHierarchy(this);
            }
        }

        public T AddComponent<T>() where T : Component, new() => (T)AddComponent(typeof(T));

        public Component AddComponent(Type type)
        {
            if (typeof(Component).IsAssignableFrom(type) == false)
            {
                throw new ArgumentException("Not a Component: " + type);
            }

            // A Transform already exists on every GameObject; a RectTransform replaces it.
            if (typeof(Transform).IsAssignableFrom(type))
            {
                Transform existing = _components[0] as RectTransform;
                if (existing != null && type == typeof(Transform)) return existing;
                if (type == typeof(RectTransform))
                {
                    RectTransform replacement = new RectTransform();
                    Initialize(replacement);
                    _components[0] = replacement;
                    return replacement;
                }
            }

            Component component = (Component)Activator.CreateInstance(type);
            Initialize(component);
            _components.Add(component);

            if (activeInHierarchy) UnityRuntime.AwakeComponent(component);
            if (activeInHierarchy) UnityRuntime.EnableComponent(component);

            return component;
        }

        private void Initialize(Component component)
        {
            component._go = this;
            component.name = name;
        }

        public T GetComponent<T>()
        {
            foreach (Component c in _components)
            {
                if (c is T typed) return typed;
            }

            return default;
        }

        public Component GetComponent(Type type)
        {
            foreach (Component c in _components)
            {
                if (type.IsInstanceOfType(c)) return c;
            }

            return null;
        }

        public T[] GetComponents<T>()
        {
            List<T> results = new List<T>();
            foreach (Component c in _components)
            {
                if (c is T typed) results.Add(typed);
            }

            return results.ToArray();
        }

        public T GetComponentInChildren<T>() => GetComponentInChildren<T>(false);

        public T GetComponentInChildren<T>(bool includeInactive)
        {
            T own = GetComponent<T>();
            if (own != null) return own;

            foreach (Transform child in transform.Children)
            {
                T found = child.gameObject.GetComponentInChildren<T>(includeInactive);
                if (found != null) return found;
            }

            return default;
        }

        public T[] GetComponentsInChildren<T>(bool includeInactive)
        {
            List<T> results = new List<T>(GetComponents<T>());
            foreach (Transform child in transform.Children)
            {
                results.AddRange(child.gameObject.GetComponentsInChildren<T>(includeInactive));
            }

            return results.ToArray();
        }

        public static GameObject CreatePrimitive(PrimitiveType type)
        {
            GameObject go = new GameObject(type.ToString());
            MeshRenderer renderer = go.AddComponent<MeshRenderer>();

            switch (type)
            {
                case PrimitiveType.Cube:
                    go.AddComponent<BoxCollider>();
                    break;
                case PrimitiveType.Capsule:
                case PrimitiveType.Sphere:
                    go.AddComponent<CapsuleCollider>();
                    break;
            }

            renderer.enabled = true;
            return go;
        }

        public static GameObject Find(string name)
            => AllObjects.FirstOrDefault(go => go.name == name && !go._destroyed);

        public static GameObject FindWithTag(string tag)
            => AllObjects.FirstOrDefault(go => go.tag == tag && !go._destroyed);
    }

    public class Transform : Component, IEnumerable
    {
        internal readonly List<Transform> Children = new List<Transform>();
        private Vector3 _localPosition;
        private Vector3 _localScale = Vector3.one;

        public Transform parent { get; private set; }

        public Vector3 localPosition
        {
            get => _localPosition;
            set => _localPosition = value;
        }

        public Vector3 position
        {
            get => parent == null ? _localPosition : parent.position + _localPosition;
            set => _localPosition = parent == null ? value : value - parent.position;
        }

        public Vector3 localScale
        {
            get => _localScale;
            set => _localScale = value;
        }

        public Vector3 lossyScale
        {
            get
            {
                Vector3 scale = _localScale;
                for (Transform t = parent; t != null; t = t.parent)
                {
                    scale = new Vector3(scale.x * t._localScale.x, scale.y * t._localScale.y, scale.z * t._localScale.z);
                }

                return scale;
            }
        }

        public Quaternion rotation { get; set; } = Quaternion.identity;
        public Quaternion localRotation { get; set; } = Quaternion.identity;

        public Vector3 forward => Vector3.forward;
        public Vector3 right => Vector3.right;
        public Vector3 up => Vector3.up;
        public int childCount => Children.Count;

        public Transform GetChild(int index) => Children[index];

        public void SetParent(Transform newParent)
        {
            SetParent(newParent, true);
        }

        public void SetParent(Transform newParent, bool worldPositionStays)
        {
            Vector3 world = position;

            parent?.Children.Remove(this);
            parent = newParent;
            newParent?.Children.Add(this);

            if (worldPositionStays) position = world;
        }

        public void Rotate(Vector3 eulers) { }
        public void Rotate(Vector3 eulers, Space relativeTo) { }
        public void Rotate(Vector3 axis, float angle) { }
        public void Rotate(Vector3 axis, float angle, Space relativeTo) { }
        public void Rotate(float x, float y, float z) { }
        public void RotateAround(Vector3 point, Vector3 axis, float angle) { }
        public void LookAt(Transform target) { }
        public void LookAt(Vector3 worldPosition) { }
        public void Translate(Vector3 translation) => position += translation;

        public Transform Find(string childName)
            => Children.FirstOrDefault(c => c.name == childName);

        public IEnumerator GetEnumerator() => Children.GetEnumerator();
    }

    public sealed class RectTransform : Transform
    {
        public Vector2 anchorMin { get; set; }
        public Vector2 anchorMax { get; set; }
        public Vector2 offsetMin { get; set; }
        public Vector2 offsetMax { get; set; }
        public Vector2 sizeDelta { get; set; }
        public Vector2 anchoredPosition { get; set; }
        public Vector2 pivot { get; set; } = new Vector2(0.5f, 0.5f);
        public Rect rect => default;
    }

    public sealed class Coroutine : YieldInstruction
    {
        internal readonly MonoBehaviour Owner;
        internal readonly Stack<IEnumerator> Stack = new Stack<IEnumerator>();
        internal float WaitSeconds;
        internal bool Done;

        internal Coroutine(MonoBehaviour owner, IEnumerator routine)
        {
            Owner = owner;
            Stack.Push(routine);
        }
    }

    public class YieldInstruction { }

    public sealed class WaitForSeconds : YieldInstruction
    {
        internal readonly float Seconds;
        public WaitForSeconds(float seconds) => Seconds = seconds;
    }

    public sealed class WaitForSecondsRealtime : CustomYieldInstruction
    {
        internal readonly float Seconds;
        public WaitForSecondsRealtime(float seconds) => Seconds = seconds;
        public override bool keepWaiting => false;
    }

    public abstract class CustomYieldInstruction : IEnumerator
    {
        public abstract bool keepWaiting { get; }
        public object Current => null;
        public bool MoveNext() => keepWaiting;
        public void Reset() { }
    }

    public sealed class WaitForEndOfFrame : YieldInstruction { }
    public sealed class WaitForFixedUpdate : YieldInstruction { }

    /// <summary>Virtual clock + the player loop.</summary>
    public static class UnityRuntime
    {
        private static readonly List<Coroutine> Coroutines = new List<Coroutine>();
        private static readonly List<Object> DestroyQueue = new List<Object>();
        private static readonly Dictionary<Type, Dictionary<string, MethodInfo>> MethodCache =
            new Dictionary<Type, Dictionary<string, MethodInfo>>();

        public static float DeltaTime { get; private set; } = 0.05f;
        public static long Frame { get; private set; }
        public static int PendingDestroyCount => DestroyQueue.Count;

        public static void Reset()
        {
            foreach (GameObject go in Object.AllObjects.ToList())
            {
                DestroyNow(go);
            }

            Object.AllObjects.Clear();
            Coroutines.Clear();
            DestroyQueue.Clear();
            MethodCache.Clear();
            Frame = 0;
            Time.ResetClock();
            Debug.Clear();
        }

        public static void Destroy(Object obj)
        {
            if (obj == null) return;
            if (!DestroyQueue.Contains(obj)) DestroyQueue.Add(obj);
        }

        public static void DestroyNow(Object obj)
        {
            if (obj == null) return;

            if (obj is GameObject go)
            {
                foreach (Component c in go._components.ToList())
                {
                    Invoke(c, "OnDestroy");
                }

                foreach (Transform child in go.transform.Children.ToList())
                {
                    DestroyNow(child.gameObject);
                }

                go.transform.SetParent(null);
                go._destroyed = true;
                Object.AllObjects.Remove(go);
                return;
            }

            if (obj is Component component)
            {
                Invoke(component, "OnDestroy");
                component._destroyed = true;

                if (component is MonoBehaviour mb) StopAllCoroutines(mb);
                component._go?._components.Remove(component);
            }
        }

        private static void FlushDestroyQueue()
        {
            if (DestroyQueue.Count == 0) return;

            foreach (Object obj in DestroyQueue.ToList())
            {
                DestroyNow(obj);
            }

            DestroyQueue.Clear();
        }

        public static Coroutine StartCoroutine(MonoBehaviour owner, IEnumerator routine)
        {
            if (owner == null || routine == null) return null;

            Coroutine coroutine = new Coroutine(owner, routine);
            Coroutines.Add(coroutine);

            // Unity runs the routine synchronously up to its first yield.
            Drive(coroutine);
            return coroutine;
        }

        public static void StopCoroutine(Coroutine coroutine)
        {
            if (coroutine != null) coroutine.Done = true;
        }

        public static void StopAllCoroutines(MonoBehaviour owner)
        {
            foreach (Coroutine c in Coroutines)
            {
                if (c.Owner == owner) c.Done = true;
            }
        }

        public static void Step(float deltaTime)
        {
            DeltaTime = deltaTime;
            Frame++;
            Time.Advance(deltaTime);

            List<MonoBehaviour> active = CollectActiveBehaviours();

            foreach (MonoBehaviour behaviour in active)
            {
                if (!behaviour._startCalled && behaviour is MonoBehaviour)
                {
                    behaviour._startCalled = true;
                    Invoke(behaviour, "Start");
                }
            }

            foreach (MonoBehaviour behaviour in active)
            {
                if (behaviour.isActiveAndEnabled) Invoke(behaviour, "Update");
            }

            StepCoroutines(deltaTime);

            foreach (MonoBehaviour behaviour in active)
            {
                if (behaviour.isActiveAndEnabled) Invoke(behaviour, "LateUpdate");
            }

            FlushDestroyQueue();
        }

        private static List<MonoBehaviour> CollectActiveBehaviours()
        {
            List<MonoBehaviour> active = new List<MonoBehaviour>(64);

            foreach (GameObject go in Object.AllObjects)
            {
                if (!go.activeInHierarchy) continue;

                foreach (Component c in go._components)
                {
                    if (c is MonoBehaviour mb && mb.enabled && !mb._destroyed) active.Add(mb);
                }
            }

            return active;
        }

        private static void StepCoroutines(float deltaTime)
        {
            for (int i = 0; i < Coroutines.Count; i++)
            {
                Coroutine coroutine = Coroutines[i];
                if (coroutine.Done) continue;
                if (coroutine.Owner == null || coroutine.Owner._destroyed)
                {
                    coroutine.Done = true;
                    continue;
                }

                if (coroutine.WaitSeconds > 0f)
                {
                    coroutine.WaitSeconds -= deltaTime;
                    if (coroutine.WaitSeconds > 0f) continue;
                }

                Drive(coroutine);
            }

            Coroutines.RemoveAll(c => c.Done);
        }

        private static void Drive(Coroutine coroutine)
        {
            int guard = 0;

            while (coroutine.Stack.Count > 0)
            {
                if (++guard > 10000) throw new InvalidOperationException("Coroutine loop guard tripped.");

                IEnumerator top = coroutine.Stack.Peek();
                bool moved;

                try
                {
                    moved = top.MoveNext();
                }
                catch (Exception exception)
                {
                    Debug.LogError("[QA] Coroutine threw: " + exception);
                    coroutine.Done = true;
                    return;
                }

                if (!moved)
                {
                    coroutine.Stack.Pop();
                    continue;
                }

                object yielded = top.Current;

                if (yielded == null) return;

                if (yielded is WaitForSeconds wait)
                {
                    coroutine.WaitSeconds = wait.Seconds;
                    return;
                }

                if (yielded is WaitForSecondsRealtime waitRealtime)
                {
                    coroutine.WaitSeconds = waitRealtime.Seconds;
                    return;
                }

                if (yielded is Coroutine other)
                {
                    if (other.Done) continue;
                    foreach (IEnumerator frame in other.Stack.Reverse())
                    {
                        coroutine.Stack.Push(frame);
                    }

                    continue;
                }

                if (yielded is IEnumerator nested)
                {
                    coroutine.Stack.Push(nested);
                    continue;
                }

                // Any other YieldInstruction: resume next frame.
                return;
            }

            coroutine.Done = true;
        }

        public static void AwakeComponent(Component component)
        {
            if (component is MonoBehaviour mb)
            {
                if (mb._awakeCalled) return;
                mb._awakeCalled = true;
            }

            Invoke(component, "Awake");
        }

        public static void EnableComponent(Component component)
        {
            if (component is MonoBehaviour mb)
            {
                if (mb._enabledCalled) return;
                mb._enabledCalled = true;
            }

            Invoke(component, "OnEnable");
        }

        public static void ActivateHierarchy(GameObject root)
        {
            foreach (GameObject go in Flatten(root))
            {
                if (!go.activeInHierarchy) continue;

                foreach (Component component in go._components)
                {
                    AwakeComponent(component);
                    EnableComponent(component);
                }
            }
        }

        public static void DeactivateHierarchy(GameObject root)
        {
            foreach (GameObject go in Flatten(root))
            {
                foreach (Component component in go._components)
                {
                    Invoke(component, "OnDisable");
                    if (component is MonoBehaviour mb) mb._enabledCalled = false;
                }
            }
        }

        private static IEnumerable<GameObject> Flatten(GameObject root)
        {
            yield return root;

            foreach (Transform child in root.transform.Children)
            {
                foreach (GameObject go in Flatten(child.gameObject))
                {
                    yield return go;
                }
            }
        }

        public static Object InstantiateObject(Object original, Vector3? position, Quaternion? rotation)
        {
            if (original is Component component)
            {
                GameObject clone = CloneHierarchy(component.gameObject);

                if (position.HasValue) clone.transform.position = position.Value;
                if (rotation.HasValue) clone.transform.rotation = rotation.Value;

                if (component.gameObject.activeSelf) clone.SetActive(true);

                return clone.GetComponent(component.GetType());
            }

            if (original is GameObject originalGo)
            {
                GameObject clone = CloneHierarchy(originalGo);
                if (position.HasValue) clone.transform.position = position.Value;
                if (rotation.HasValue) clone.transform.rotation = rotation.Value;
                if (originalGo.activeSelf) clone.SetActive(true);
                return clone;
            }

            return original;
        }

        private static GameObject CloneHierarchy(GameObject original)
        {
            GameObject clone = new GameObject(original.name + "(Clone)");
            clone.SetActive(false);
            clone.tag = original.tag;
            clone.layer = original.layer;
            clone.transform.localPosition = original.transform.localPosition;
            clone.transform.localScale = original.transform.localScale;
            clone.transform.rotation = original.transform.rotation;

            foreach (Component source in original._components)
            {
                if (source is Transform) continue;

                Component copy = (Component)Activator.CreateInstance(source.GetType());
                copy._go = clone;
                copy.name = clone.name;
                CopyFields(source, copy);
                clone._components.Add(copy);
            }

            foreach (Transform child in original.transform.Children)
            {
                GameObject childClone = CloneHierarchy(child.gameObject);
                childClone.transform.SetParent(clone.transform, false);
                childClone.transform.localPosition = child.localPosition;
                if (child.gameObject.activeSelf) childClone.SetActive(true);
            }

            return clone;
        }

        private static void CopyFields(object source, object target)
        {
            Type type = source.GetType();

            while (type != null && type != typeof(Component) && type != typeof(object))
            {
                foreach (FieldInfo field in type.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                {
                    if (field.IsInitOnly || field.Name == "_go" || field.Name == "_awakeCalled" ||
                        field.Name == "_startCalled" || field.Name == "_enabledCalled")
                    {
                        continue;
                    }

                    field.SetValue(target, field.GetValue(source));
                }

                type = type.BaseType;
            }
        }

        public static void Invoke(object target, string methodName)
        {
            if (target == null) return;

            MethodInfo method = FindMethod(target.GetType(), methodName);
            if (method == null) return;

            try
            {
                method.Invoke(target, null);
            }
            catch (TargetInvocationException exception)
            {
                Debug.LogError("[QA] " + target.GetType().Name + "." + methodName + " threw: " + exception.InnerException);
            }
        }

        private static MethodInfo FindMethod(Type type, string methodName)
        {
            if (!MethodCache.TryGetValue(type, out Dictionary<string, MethodInfo> map))
            {
                map = new Dictionary<string, MethodInfo>();
                MethodCache[type] = map;
            }

            if (map.TryGetValue(methodName, out MethodInfo cached)) return cached;

            MethodInfo found = null;
            for (Type t = type; t != null && t != typeof(MonoBehaviour); t = t.BaseType)
            {
                found = t.GetMethod(methodName,
                    BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);

                if (found != null) break;
            }

            map[methodName] = found;
            return found;
        }
    }

    public static class Application
    {
        public static bool isPlaying => true;
        public static bool isEditor => false;
        public static string persistentDataPath { get; set; } = "/tmp/hotel_qa";
        public static string dataPath => persistentDataPath;
        public static int targetFrameRate { get; set; }
        public static void Quit() { }
    }

    public static class Time
    {
        private static float _time;

        public static float deltaTime => UnityRuntime.DeltaTime;
        public static float unscaledDeltaTime => UnityRuntime.DeltaTime;
        public static float time => _time;
        public static float unscaledTime => _time;
        public static float realtimeSinceStartup => _time;
        public static float timeScale { get; set; } = 1f;
        public static int frameCount => (int)UnityRuntime.Frame;

        internal static void Advance(float dt) => _time += dt;
        internal static void ResetClock() => _time = 0f;
    }

    public static class Random
    {
        private static System.Random _random = new System.Random(12345);

        public static void InitState(int seed) => _random = new System.Random(seed);

        public static int Range(int minInclusive, int maxExclusive)
        {
            if (maxExclusive <= minInclusive) return minInclusive;
            return _random.Next(minInclusive, maxExclusive);
        }

        public static float Range(float minInclusive, float maxInclusive)
            => minInclusive + (float)_random.NextDouble() * (maxInclusive - minInclusive);

        public static float value => (float)_random.NextDouble();
    }

    public static class Debug
    {
        public static readonly List<string> Logs = new List<string>();
        public static readonly List<string> Errors = new List<string>();
        public static readonly List<string> Warnings = new List<string>();

        public static void Clear()
        {
            Logs.Clear();
            Errors.Clear();
            Warnings.Clear();
        }

        public static void Log(object message) => Logs.Add(message?.ToString() ?? "null");
        public static void Log(object message, Object context) => Log(message);

        public static void LogWarning(object message)
        {
            string text = message?.ToString() ?? "null";
            Warnings.Add(text);
            Console.WriteLine("  [warn] " + text);
        }

        public static void LogWarning(object message, Object context) => LogWarning(message);

        public static void LogError(object message)
        {
            string text = message?.ToString() ?? "null";
            Errors.Add(text);
            Console.WriteLine("  [error] " + text);
        }

        public static void LogError(object message, Object context) => LogError(message);
        public static void LogException(Exception exception) => LogError(exception);
        public static void LogException(Exception exception, Object context) => LogError(exception);
        public static void LogFormat(string format, params object[] args) => Log(string.Format(format, args));
    }

    public static class Screen
    {
        public static int width => 1920;
        public static int height => 1080;
    }

    public static class Cursor
    {
        public static CursorLockMode lockState { get; set; }
        public static bool visible { get; set; }
    }

    public enum CursorLockMode { None, Locked, Confined }

    public enum KeyCode
    {
        None = 0, Backspace = 8, Tab = 9, Return = 13, Escape = 27, Space = 32,
        Alpha0 = 48, Alpha1 = 49, Alpha2 = 50, Alpha3 = 51,
        A = 97, D = 100, E = 101, F = 102, M = 109, Q = 113, R = 114, S = 115, T = 116, W = 119,
        LeftShift = 304, RightShift = 303, LeftControl = 306, LeftAlt = 308,
        Mouse0 = 323, Mouse1 = 324
    }

    public static class Input
    {
        public static bool GetKey(KeyCode key) => false;
        public static bool GetKeyDown(KeyCode key) => false;
        public static bool GetKeyUp(KeyCode key) => false;
        public static bool GetButton(string buttonName) => false;
        public static bool GetButtonDown(string buttonName) => false;
        public static bool GetMouseButton(int button) => false;
        public static bool GetMouseButtonDown(int button) => false;
        public static float GetAxis(string axisName) => 0f;
        public static float GetAxisRaw(string axisName) => 0f;
        public static Vector3 mousePosition => Vector3.zero;
    }

    public static class Resources
    {
        public static T Load<T>(string path) where T : Object => default;
    }

    public static class PlayerPrefs
    {
        public static void SetInt(string key, int value) { }
        public static int GetInt(string key, int defaultValue = 0) => defaultValue;
        public static void SetString(string key, string value) { }
        public static string GetString(string key, string defaultValue = "") => defaultValue;
        public static void Save() { }
    }

    public enum Space { World, Self }

    // ----- Attributes -------------------------------------------------------

    [AttributeUsage(AttributeTargets.Field)]
    public sealed class SerializeField : Attribute { }

    [AttributeUsage(AttributeTargets.Field)]
    public sealed class SerializeReference : Attribute { }

    [AttributeUsage(AttributeTargets.Field | AttributeTargets.Property | AttributeTargets.Class | AttributeTargets.Struct)]
    public sealed class HeaderAttribute : Attribute
    {
        public HeaderAttribute(string header) { }
    }

    [AttributeUsage(AttributeTargets.Field | AttributeTargets.Property | AttributeTargets.Method | AttributeTargets.Class)]
    public sealed class TooltipAttribute : Attribute
    {
        public TooltipAttribute(string tooltip) { }
    }

    [AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
    public sealed class RangeAttribute : Attribute
    {
        public RangeAttribute(float min, float max) { }
    }

    [AttributeUsage(AttributeTargets.Field)]
    public sealed class MinAttribute : Attribute
    {
        public MinAttribute(float min) { }
    }

    [AttributeUsage(AttributeTargets.Field)]
    public sealed class SpaceAttribute : Attribute
    {
        public SpaceAttribute() { }
        public SpaceAttribute(float height) { }
    }

    [AttributeUsage(AttributeTargets.Field)]
    public sealed class TextAreaAttribute : Attribute
    {
        public TextAreaAttribute() { }
        public TextAreaAttribute(int minLines, int maxLines) { }
    }

    [AttributeUsage(AttributeTargets.Class, AllowMultiple = true)]
    public sealed class RequireComponent : Attribute
    {
        public RequireComponent(Type requiredComponent) { }
        public RequireComponent(Type a, Type b) { }
    }

    [AttributeUsage(AttributeTargets.Class)]
    public sealed class DisallowMultipleComponent : Attribute { }

    [AttributeUsage(AttributeTargets.Method)]
    public sealed class ContextMenu : Attribute
    {
        public ContextMenu(string itemName) { }
        public ContextMenu(string itemName, bool isValidateFunction) { }
    }

    [AttributeUsage(AttributeTargets.Class)]
    public sealed class AddComponentMenu : Attribute
    {
        public AddComponentMenu(string menuName) { }
    }

    [AttributeUsage(AttributeTargets.Class)]
    public sealed class ExecuteAlways : Attribute { }

    [AttributeUsage(AttributeTargets.Class)]
    public sealed class DefaultExecutionOrder : Attribute
    {
        public DefaultExecutionOrder(int order) { }
    }

    public interface ISerializationCallbackReceiver
    {
        void OnBeforeSerialize();
        void OnAfterDeserialize();
    }
}
