using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace OpwnWorld.Game
{
    public sealed class PhoneSwipe : MonoBehaviour, IDragHandler, IEndDragHandler
    {
        public Action goHome;
        public Action<int> turn;
        public void OnDrag(PointerEventData e) { e.eligibleForClick = false; }
        public void OnEndDrag(PointerEventData e)
        {
            var delta=e.position-e.pressPosition;
            if(Mathf.Abs(delta.x)>Mathf.Abs(delta.y))
            {
                if(Mathf.Abs(delta.x)>Screen.width*.065f) turn?.Invoke(delta.x<0?1:-1);
            }
            else if(Mathf.Abs(delta.y)>Screen.height*.045f) goHome?.Invoke();
        }
    }
}
