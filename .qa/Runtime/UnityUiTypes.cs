// uGUI / TextMeshPro / EventSystems / AI stand-ins. They hold the same data the real
// components hold, so UI wiring and localized text can be asserted headlessly.
using System;
using System.Collections.Generic;

namespace UnityEngine.Events
{
    public delegate void UnityAction();
    public delegate void UnityAction<T0>(T0 arg0);

    public class UnityEvent
    {
        private readonly List<UnityAction> _listeners = new List<UnityAction>();

        public void AddListener(UnityAction call) => _listeners.Add(call);
        public void RemoveListener(UnityAction call) => _listeners.Remove(call);
        public void RemoveAllListeners() => _listeners.Clear();
        public int ListenerCount => _listeners.Count;

        public void Invoke()
        {
            foreach (UnityAction listener in _listeners.ToArray()) listener();
        }
    }

    public class UnityEvent<T0>
    {
        private readonly List<UnityAction<T0>> _listeners = new List<UnityAction<T0>>();
        public void AddListener(UnityAction<T0> call) => _listeners.Add(call);
        public void RemoveListener(UnityAction<T0> call) => _listeners.Remove(call);

        public void Invoke(T0 arg0)
        {
            foreach (UnityAction<T0> listener in _listeners.ToArray()) listener(arg0);
        }
    }
}

namespace UnityEngine.SceneManagement
{
    public struct Scene
    {
        public string name => string.Empty;
        public string path => string.Empty;
        public int buildIndex => 0;
        public bool isLoaded => true;
        public bool IsValid() => true;
        public GameObject[] GetRootGameObjects() => Array.Empty<GameObject>();
    }

    public static class SceneManager
    {
        public static Scene GetActiveScene() => default;
        public static void LoadScene(string sceneName) { }
    }
}

namespace UnityEngine.UI
{
    using UnityEngine.Events;

    public class Graphic : Behaviour
    {
        public Color color { get; set; } = Color.white;
        public bool raycastTarget { get; set; } = true;
        public RectTransform rectTransform => transform as RectTransform;
        public Canvas canvas => GetComponentInParent<Canvas>();
        public virtual void SetAllDirty() { }
    }

    public class MaskableGraphic : Graphic
    {
        public bool maskable { get; set; }
    }

    public class Image : MaskableGraphic
    {
        public Sprite sprite { get; set; }
        public Image.Type type { get; set; }
        public bool preserveAspect { get; set; }
        public float fillAmount { get; set; }

        public enum Type { Simple, Sliced, Tiled, Filled }
    }

    public class Sprite : Object { }

    public class Selectable : Behaviour
    {
        public bool interactable { get; set; } = true;
        public Graphic targetGraphic { get; set; }

        public enum Transition { None, ColorTint, SpriteSwap, Animation }
    }

    public class Button : Selectable
    {
        public ButtonClickedEvent onClick { get; } = new ButtonClickedEvent();

        public class ButtonClickedEvent : UnityEvent { }
    }

    public class Toggle : Selectable
    {
        public bool isOn { get; set; }
        public UnityEvent<bool> onValueChanged { get; } = new UnityEvent<bool>();
    }

    public class Slider : Selectable
    {
        public float value { get; set; }
        public UnityEvent<float> onValueChanged { get; } = new UnityEvent<float>();
    }

    public class Text : MaskableGraphic
    {
        public string text { get; set; } = string.Empty;
        public int fontSize { get; set; }
    }

    public class CanvasScaler : Behaviour
    {
        public ScaleMode uiScaleMode { get; set; }
        public Vector2 referenceResolution { get; set; }
        public ScreenMatchMode screenMatchMode { get; set; }
        public float matchWidthOrHeight { get; set; }
        public float referencePixelsPerUnit { get; set; }
        public Unit scaleFactor { get; set; }

        public enum ScaleMode { ConstantPixelSize, ScaleWithScreenSize, ConstantPhysicalSize }
        public enum ScreenMatchMode { MatchWidthOrHeight, Expand, Shrink }
        public enum Unit { Centimeters, Millimeters, Inches, Points, Picas }
    }

    public class GraphicRaycaster : Behaviour
    {
        public bool ignoreReversedGraphics { get; set; }
    }

    public class Mask : Behaviour { }
    public class RectMask2D : Behaviour { }

    public static class LayoutRebuilder
    {
        public static void ForceRebuildLayoutImmediate(RectTransform rectTransform) { }
    }

    public class HorizontalLayoutGroup : Behaviour
    {
        public float spacing { get; set; }
    }

    public class VerticalLayoutGroup : Behaviour
    {
        public float spacing { get; set; }
    }
}

namespace UnityEngine.EventSystems
{
    public class EventSystem : Behaviour
    {
        public static EventSystem current => FindObjectOfType<EventSystem>();
        public GameObject currentSelectedGameObject => null;
        public void SetSelectedGameObject(GameObject selected) { }
    }

    public class BaseInputModule : Behaviour { }
    public class PointerInputModule : BaseInputModule { }

    public class StandaloneInputModule : PointerInputModule
    {
        public string horizontalAxis { get; set; }
        public string verticalAxis { get; set; }
        public string submitButton { get; set; }
        public string cancelButton { get; set; }
    }

    public class PointerEventData
    {
        public GameObject pointerPress { get; set; }
    }

    public interface IPointerClickHandler
    {
        void OnPointerClick(PointerEventData eventData);
    }
}

namespace TMPro
{
    using UnityEngine;
    using UnityEngine.UI;

    public enum TextAlignmentOptions
    {
        TopLeft, Top, TopRight, Left, Center, Right, BottomLeft, Bottom, BottomRight,
        MidlineLeft, Midline, MidlineRight, Justified, Flush
    }

    public enum FontStyles { Normal, Bold, Italic, Underline }

    public class TMP_FontAsset : Object { }

    public class TMP_Settings : Object
    {
        public static TMP_Settings instance => null;
        public static TMP_FontAsset defaultFontAsset => null;
    }

    public class TMP_Text : MaskableGraphic
    {
        public string text { get; set; } = string.Empty;
        public float fontSize { get; set; }
        public TextAlignmentOptions alignment { get; set; }
        public FontStyles fontStyle { get; set; }
        public TMP_FontAsset font { get; set; }
        public bool richText { get; set; } = true;
        public bool enableAutoSizing { get; set; }
        public float preferredWidth => 0f;
        public float preferredHeight => 0f;
        public void ForceMeshUpdate() { }
        public void SetText(string value) => text = value;
    }

    public class TextMeshProUGUI : TMP_Text { }

    public class TextMeshPro : TMP_Text { }

    public class TMP_InputField : Selectable
    {
        public string text { get; set; } = string.Empty;
    }
}

namespace UnityEngine.AI
{
    public class NavMeshAgent : Behaviour
    {
        public float speed { get; set; }
        public bool isOnNavMesh => false;
        public bool isStopped { get; set; }
        public bool pathPending => false;
        public float remainingDistance => 0f;
        public Vector3 destination { get; set; }
        public bool SetDestination(Vector3 target) => true;
        public void ResetPath() { }
        public void Warp(Vector3 newPosition) { }
    }

    public struct NavMeshHit
    {
        public Vector3 position => Vector3.zero;
    }

    public static class NavMesh
    {
        public static bool SamplePosition(Vector3 sourcePosition, out NavMeshHit hit, float maxDistance, int areaMask)
        {
            hit = default;
            return false;
        }
    }
}
