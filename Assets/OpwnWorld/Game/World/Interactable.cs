using UnityEngine;

namespace OpwnWorld.Game
{
    public enum InteractableKind { Place, Npc, Object, Street }

    /// <summary>
    /// Marks something the player can tap: an establishment, a person or an object inside a place.
    /// Plain data only; the input layer turns it into a simulation InteractionTarget.
    /// </summary>
    public class Interactable : MonoBehaviour
    {
        public InteractableKind kind;
        public string placeId = "";
        public string npcId = "";
        public string objectType = "";
        public string objectId = "";
        public string objectOwner = "";
        /// <summary>Street encounters: index of the spot in today's list (see StreetEventSystem).</summary>
        public int streetIndex = -1;
        /// <summary>World-space point (on the ground) the player should walk to in order to use it.</summary>
        public Vector3 focusPoint;
    }
}
