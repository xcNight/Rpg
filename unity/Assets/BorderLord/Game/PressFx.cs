// 按下時縮小一點、放開時彈回來的回饋效果（按鈕、卡片、導覽列都用）。
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace BorderLord.App
{
    public sealed class PressFx : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        public float Pressed = 0.94f;
        float target = 1, scale = 1;
        Selectable sel;

        void Awake() => sel = GetComponent<Selectable>();

        public void OnPointerDown(PointerEventData e)
        {
            if (sel != null && !sel.IsInteractable()) return;
            target = Pressed;
        }

        public void OnPointerUp(PointerEventData e) => target = 1;
        public void OnPointerExit(PointerEventData e) => target = 1;

        void OnDisable()
        {
            target = scale = 1;
            transform.localScale = Vector3.one;
        }

        void Update()
        {
            if (Mathf.Abs(scale - target) < 0.001f) return;
            scale = Mathf.Lerp(scale, target, 1 - Mathf.Exp(-Time.unscaledDeltaTime * 28));
            if (Mathf.Abs(scale - target) < 0.002f) scale = target;
            transform.localScale = new Vector3(scale, scale, 1);
        }
    }
}
