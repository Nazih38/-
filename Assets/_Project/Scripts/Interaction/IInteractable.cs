using HotelTycoon.Core;
using UnityEngine;

namespace HotelTycoon.Interaction
{
    /// <summary>
    /// Anything the player can look at and press E on. Implementations build their
    /// prompt from localization keys, so the interaction layer never hard-codes text.
    /// </summary>
    public interface IInteractable
    {
        bool CanInteract { get; }

        /// <summary>Localized prompt shown by the HUD while this object is focused.</summary>
        string GetPrompt(LocalizationManager localization);

        void Interact(GameObject interactor);
    }
}
