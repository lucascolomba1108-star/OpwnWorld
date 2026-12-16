using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace OpwnWorld.Game
{
    public sealed class PhoneSwipe : MonoBehaviour, IDragHandler, IEndDragHandler
    {
        public Action goHome;
        public void OnDrag(PointerEventData e) { e.eligibleForClick = false; }
        public void OnEndDrag(PointerEventData e)
        {
            if (e.pressPosition.y - e.position.y > Screen.height * .045f) goHome?.Invoke();
        }
    }
}
