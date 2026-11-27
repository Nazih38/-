using System;
using HotelTycoon.Core;
using UnityEngine;

namespace HotelTycoon.Interaction
{
    /// <summary>
    /// Raycasts forward from the camera and exposes the focused IInteractable.
    /// The prompt string is rebuilt only when focus changes (or after interacting),
    /// never every frame, so localized string allocation stays out of Update().
    /// </summary>
    public sealed class PlayerInteraction : MonoBehaviour
    {
        [Header("Raycast")]
        [SerializeField] private Camera _camera;
        [SerializeField, Min(0.1f)] private float _range = 3f;
        [SerializeField] private LayerMask _interactableMask = ~0;
        [SerializeField] private KeyCode _interactKey = KeyCode.E;

        private LocalizationManager _localization;
        private IInteractable _focused;
        private string _currentPrompt = string.Empty;

        /// <summary>Localized prompt; empty string means "nothing focused".</summary>
        public event Action<string> PromptChanged;

        public IInteractable Focused => _focused;

        /// <summary>Injected by GameManager; the interaction layer owns no singleton lookup.</summary>
        public void Initialize(LocalizationManager localization)
        {
            _localization = localization;

            if (_camera == null)
            {
                _camera = Camera.main;
            }

            if (_localization != null)
            {
                _localization.LanguageChanged += HandleLanguageChanged;
            }
        }

        private void OnDestroy()
        {
            if (_localization != null)
            {
                _localization.LanguageChanged -= HandleLanguageChanged;
            }
        }

        private void Update()
        {
            if (_camera == null)
            {
                return;
            }

            IInteractable previous = _focused;
            _focused = ResolveFocus();

            if (!ReferenceEquals(previous, _focused))
            {
                RefreshPrompt();
            }

            if (_focused != null && _focused.CanInteract && Input.GetKeyDown(_interactKey))
            {
                _focused.Interact(gameObject);

                // Status may have changed, so rebuild the prompt once after the action.
                RefreshPrompt();
            }
        }

        private IInteractable ResolveFocus()
        {
            Ray ray = new Ray(_camera.transform.position, _camera.transform.forward);
            if (!Physics.Raycast(ray, out RaycastHit hit, _range, _interactableMask, QueryTriggerInteraction.Ignore))
            {
                return null;
            }

            // GetComponentInParent supports colliders on children (door frames, handles).
            return hit.collider.GetComponentInParent<IInteractable>();
        }

        private void RefreshPrompt()
        {
            string prompt = _localization != null && _focused != null
                ? _focused.GetPrompt(_localization)
                : string.Empty;

            if (prompt == _currentPrompt)
            {
                return;
            }

            _currentPrompt = prompt;
            PromptChanged?.Invoke(_currentPrompt);
        }

        private void HandleLanguageChanged(GameLanguage language)
        {
            RefreshPrompt();
        }
    }
}
