// Engine components the hotel scripts touch (colliders, renderers, camera, canvas,
// physics) plus a JsonUtility that mirrors Unity's field-only serializer.
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;

namespace UnityEngine
{
    public struct LayerMask
    {
        public int value;
        public static implicit operator LayerMask(int intVal) => new LayerMask { value = intVal };
        public static implicit operator int(LayerMask mask) => mask.value;
        public static int GetMask(params string[] layerNames) => 0;
        public static int NameToLayer(string layerName) => 0;
    }

    public enum QueryTriggerInteraction { UseGlobal, Ignore, Collide }

    public struct Ray
    {
        public Ray(Vector3 origin, Vector3 direction) { this.origin = origin; this.direction = direction; }
        public Vector3 origin { get; set; }
        public Vector3 direction { get; set; }
    }

    public struct RaycastHit
    {
        public Collider collider => null;
        public Vector3 point => Vector3.zero;
        public Vector3 normal => Vector3.zero;
        public float distance => 0f;
        public Transform transform => null;
    }

    public static class Physics
    {
        /// <summary>No colliders exist headlessly, so nothing is ever focused.</summary>
        public static bool Raycast(Ray ray, out RaycastHit hitInfo) { hitInfo = default; return false; }
        public static bool Raycast(Ray ray, out RaycastHit hitInfo, float maxDistance) { hitInfo = default; return false; }
        public static bool Raycast(Ray ray, out RaycastHit hitInfo, float maxDistance, int layerMask) { hitInfo = default; return false; }

        public static bool Raycast(Ray ray, out RaycastHit hitInfo, float maxDistance, int layerMask, QueryTriggerInteraction queryTriggerInteraction)
        { hitInfo = default; return false; }

        public static bool Raycast(Vector3 origin, Vector3 direction, out RaycastHit hitInfo, float maxDistance)
        { hitInfo = default; return false; }

        public static Collider[] OverlapSphere(Vector3 position, float radius) => Array.Empty<Collider>();
    }

    public enum PrimitiveType { Sphere, Capsule, Cylinder, Cube, Plane, Quad }

    public class Collider : Component
    {
        public bool isTrigger { get; set; }
        public bool enabled { get; set; } = true;
        public Bounds bounds => default;
    }

    public struct Bounds
    {
        public Vector3 center { get; set; }
        public Vector3 size { get; set; }
        public Vector3 extents => Vector3.zero;
    }

    public class BoxCollider : Collider
    {
        public Vector3 center { get; set; }
        public Vector3 size { get; set; }
    }

    public class CapsuleCollider : Collider
    {
        public Vector3 center { get; set; }
        public float radius { get; set; }
        public float height { get; set; }
    }

    public class CharacterController : Collider
    {
        public float height { get; set; }
        public float radius { get; set; }
        public Vector3 center { get; set; }
        public float stepOffset { get; set; }
        public float slopeLimit { get; set; }
        public float skinWidth { get; set; }
        public bool isGrounded => true;
        public Vector3 velocity => Vector3.zero;
        public void Move(Vector3 motion) => transform.position += motion;
        public void SimpleMove(Vector3 speed) => transform.position += speed * Time.deltaTime;
    }

    public class Renderer : Component
    {
        public bool enabled { get; set; } = true;
        public Material material { get; set; }
        public Material sharedMaterial { get; set; }
        public Material[] materials { get; set; }
        public Bounds bounds => default;

        internal readonly Dictionary<int, Color> Colors = new Dictionary<int, Color>();

        public void GetPropertyBlock(MaterialPropertyBlock properties)
        {
            if (properties == null) return;
            foreach (KeyValuePair<int, Color> pair in Colors) properties.SetColor(pair.Key, pair.Value);
        }

        public void SetPropertyBlock(MaterialPropertyBlock properties)
        {
            if (properties == null) return;
            Colors.Clear();
            foreach (KeyValuePair<int, Color> pair in properties.Colors) Colors[pair.Key] = pair.Value;
        }

        public void SetPropertyBlock(MaterialPropertyBlock properties, int materialIndex) => SetPropertyBlock(properties);
    }

    public class MeshRenderer : Renderer { }

    public class MeshFilter : Component
    {
        public Mesh mesh { get; set; }
    }

    public class Mesh : Object { }

    public class Material : Object
    {
        public Material(Shader shader) { }
        public Color color { get; set; }
        public void SetColor(string name, Color value) { }
        public void SetColor(int nameID, Color value) { }
        public void SetFloat(string name, float value) { }
        public Color GetColor(string name) => Color.white;
    }

    public sealed class MaterialPropertyBlock
    {
        internal readonly Dictionary<int, Color> Colors = new Dictionary<int, Color>();

        public void SetColor(int nameID, Color value) => Colors[nameID] = value;
        public void SetColor(string name, Color value) => Colors[Shader.PropertyToID(name)] = value;
        public void SetFloat(int nameID, float value) { }
        public void SetFloat(string name, float value) { }
        public void Clear() => Colors.Clear();
    }

    public class Shader : Object
    {
        private static readonly Dictionary<string, int> Ids = new Dictionary<string, int>();

        public static int PropertyToID(string name)
        {
            if (!Ids.TryGetValue(name, out int id))
            {
                id = Ids.Count + 1;
                Ids[name] = id;
            }

            return id;
        }

        public static Shader Find(string name) => new Shader { name = name };
    }

    public enum LightType { Spot, Directional, Point, Area, Rectangle, Disc }
    public enum LightShadows { None, Hard, Soft }

    public class Light : Behaviour
    {
        public LightType type { get; set; }
        public float intensity { get; set; }
        public float range { get; set; }
        public float spotAngle { get; set; }
        public Color color { get; set; }
        public LightShadows shadows { get; set; }
    }

    public enum CameraClearFlags { Skybox = 1, Color = 2, SolidColor = 2, Depth = 3, Nothing = 4 }

    public class Camera : Behaviour
    {
        public static Camera main
            => (Camera)FindObjectOfType<Camera>();

        public float fieldOfView { get; set; }
        public float nearClipPlane { get; set; }
        public float farClipPlane { get; set; }
        public CameraClearFlags clearFlags { get; set; }
        public Color backgroundColor { get; set; }
        public int depth { get; set; }
        public float orthographicSize { get; set; }
        public bool orthographic { get; set; }
        public Ray ScreenPointToRay(Vector3 pos) => default;
        public Vector3 WorldToScreenPoint(Vector3 position) => Vector3.zero;
    }

    public class AudioListener : Behaviour { }

    /// <summary>Headless stand-in for a clip: the QA suite only checks dispatch, not sound.</summary>
    public class AudioClip : Object
    {
        public float length { get; set; }
    }

    /// <summary>
    /// Headless AudioSource. PlayOneShot records what it was asked to play so tests can
    /// prove the AudioManager respected the mute toggle; nothing is audible.
    /// </summary>
    public class AudioSource : Behaviour
    {
        public AudioClip clip { get; set; }
        public bool loop { get; set; }
        public bool playOnAwake { get; set; } = true;
        public bool mute { get; set; }
        public bool isPlaying { get; private set; }
        public float volume { get; set; } = 1f;

        public AudioClip lastClip { get; private set; }
        public int playCount { get; private set; }

        public void Play() => isPlaying = true;
        public void Stop() => isPlaying = false;

        public void PlayOneShot(AudioClip audioClip)
        {
            lastClip = audioClip;
            playCount++;
        }

        public void PlayOneShot(AudioClip audioClip, float volumeScale)
        {
            lastClip = audioClip;
            playCount++;
        }
    }

    public enum RenderMode { ScreenSpaceOverlay, ScreenSpaceCamera, WorldSpace }

    public class Canvas : Behaviour
    {
        public RenderMode renderMode { get; set; }
        public int sortingOrder { get; set; }
        public Camera worldCamera { get; set; }
        public float planeDistance { get; set; }
        public bool overrideSorting { get; set; }
    }

    public class CanvasRenderer : Component { }

    public class CanvasGroup : Behaviour
    {
        public float alpha { get; set; }
        public bool interactable { get; set; }
        public bool blocksRaycasts { get; set; }
    }

    /// <summary>
    /// Unity-compatible JSON: public fields only (never properties), field names as-is,
    /// and ISerializationCallbackReceiver invoked after deserialization.
    /// </summary>
    public static class JsonUtility
    {
        private static readonly JsonSerializerOptions Options = CreateOptions();

        private static JsonSerializerOptions CreateOptions()
        {
            JsonSerializerOptions options = new JsonSerializerOptions
            {
                IncludeFields = true,
                WriteIndented = false,
                NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals
            };

            DefaultJsonTypeInfoResolver resolver = new DefaultJsonTypeInfoResolver();
            resolver.Modifiers.Add(typeInfo =>
            {
                for (int i = typeInfo.Properties.Count - 1; i >= 0; i--)
                {
                    if (typeInfo.Properties[i].AttributeProvider is PropertyInfo) typeInfo.Properties.RemoveAt(i);
                }
            });

            options.TypeInfoResolver = resolver;
            return options;
        }

        public static string ToJson(object obj) => ToJson(obj, false);

        public static string ToJson(object obj, bool prettyPrint)
        {
            if (obj == null) return "{}";
            return JsonSerializer.Serialize(obj, obj.GetType(), prettyPrint ? PrettyOptions() : Options);
        }

        public static T FromJson<T>(string json)
        {
            if (string.IsNullOrEmpty(json)) return default;

            T result = JsonSerializer.Deserialize<T>(json, Options);
            if (result != null) InvokeCallbacks(result);
            return result;
        }

        public static object FromJson(string json, Type type)
        {
            object result = JsonSerializer.Deserialize(json, type, Options);
            if (result != null) InvokeCallbacks(result);
            return result;
        }

        private static JsonSerializerOptions PrettyOptions()
        {
            JsonSerializerOptions pretty = new JsonSerializerOptions(Options) { WriteIndented = true };
            return pretty;
        }

        private static void InvokeCallbacks(object root)
        {
            if (root == null) return;

            if (root is ISerializationCallbackReceiver receiver)
            {
                receiver.OnAfterDeserialize();
            }

            foreach (FieldInfo field in root.GetType().GetFields(BindingFlags.Instance | BindingFlags.Public))
            {
                object value = field.GetValue(root);
                if (value == null) continue;

                if (value is System.Collections.IEnumerable enumerable && !(value is string))
                {
                    foreach (object item in enumerable) InvokeCallbacks(item);
                }
            }
        }
    }
}
