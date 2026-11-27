using UnityEngine;

namespace HotelTycoon.Core
{
    /// <summary>
    /// Stores a greybox colour on the object itself so it survives scene serialization.
    ///
    /// MaterialPropertyBlock values are runtime-only: a scene re-opened after the generator
    /// saved it would show default white primitives. Baking the colour into a component
    /// (which Unity serializes) and applying it in Awake keeps the greybox identical in the
    /// Scene view, in Play mode and after reload, without creating material assets or
    /// instantiating a material per object.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class GreyboxTint : MonoBehaviour
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");

        [SerializeField] private Color _color = new Color(0.5f, 0.5f, 0.5f, 1f);

        public Color Color => _color;

        private void Awake()
        {
            Apply();
        }

        /// <summary>Sets and immediately applies the colour (also used by edit-mode tooling).</summary>
        public void SetColor(Color color)
        {
            _color = color;
            Apply();
        }

        private void Apply()
        {
            Renderer renderer = GetComponent<Renderer>();
            if (renderer == null)
            {
                return;
            }

            MaterialPropertyBlock block = new MaterialPropertyBlock();
            renderer.GetPropertyBlock(block);
            block.SetColor(BaseColorId, _color); // URP Lit
            block.SetColor(ColorId, _color);     // Built-in Standard
            renderer.SetPropertyBlock(block);
        }
    }
}
