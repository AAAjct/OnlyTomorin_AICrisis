using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace TomorinTrial
{
    internal sealed class TrialSaveSlots : MonoBehaviour
    {
        System.Action back;
        Button first;
        Font font;

        internal static TrialSaveSlots Open(RectTransform root, Font font,
            System.Action<WorldSave> load, System.Action back)
        {
            var overlay = new GameObject("Save slots", typeof(RectTransform), typeof(Image));
            var rect = (RectTransform)overlay.transform;
            rect.SetParent(root, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            overlay.GetComponent<Image>().color = CyberMenu.Veil;
            var panel = overlay.AddComponent<TrialSaveSlots>();
            panel.font = font;
            panel.back = back;
            panel.Build(load);
            EventSystem.current.SetSelectedGameObject(null);
            return panel;
        }

        void Build(System.Action<WorldSave> load)
        {
            var card = Box("Slots", (RectTransform)transform, 0, 650, 744, CyberMenu.Glass);
            card.localScale = Vector3.one * Mathf.Min(1, ((RectTransform)transform).rect.height / 780);
            TrialModalBackdrop.Bind((RectTransform)transform, card, Close);
            Caption(card, "加载游戏", 320, 38).font = CyberMenu.Brush;
            for (int i = 0; i < WorldSave.Count; i++)
            {
                int slot = i;
                var data = WorldSave.Read(slot);
                string name = slot == 0 ? "自动存档" : $"存档  {slot:00}";
                var row = Box(name, card, 245 - i * 55, 558, 49, CyberMenu.Tile);
                var title = Caption(row, name, 0, 21);
                title.rectTransform.anchoredPosition = new Vector2(-187, 0);
                if (slot == 0) title.color = new Color(1, .78f, .42f);
                var detail = Caption(row, data == null ? "空" :
                    $"{data.date}       {(int)data.seconds/3600:00}:{(int)data.seconds/60%60:00}:{(int)data.seconds%60:00}", 0, 19);
                detail.rectTransform.anchoredPosition = new Vector2(80, 0);
                if (data == null) { detail.color = new Color(.6f,.63f,.65f); continue; }
                var button = MakeButton(row);
                button.onClick.AddListener(() =>
                {
                    Destroy(gameObject);
                    load(data);
                });
            }
            var cancel = Box("Back", card, -317, 210, 52, Color.clear);
            Caption(cancel, "返回", 0, 25);
            MakeButton(cancel).onClick.AddListener(Close);
        }

        Button MakeButton(RectTransform row)
        {
            var button = row.gameObject.AddComponent<Button>();
            button.transition = Selectable.Transition.None;
            row.gameObject.AddComponent<TrialMenuFocus>();
            if (!first) first = button;
            return button;
        }

        static RectTransform Box(string name, RectTransform parent, float y, float w, float h, Color tint)
        {
            var image = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            var rect = image.rectTransform;
            rect.SetParent(parent, false);
            rect.sizeDelta = new Vector2(w, h);
            rect.anchoredPosition = new Vector2(0, y);
            image.color = tint;
            return rect;
        }

        Text Caption(RectTransform parent, string value, float y, int size)
        {
            var label = new GameObject("Caption", typeof(RectTransform), typeof(Text)).GetComponent<Text>();
            label.rectTransform.SetParent(parent, false);
            label.rectTransform.sizeDelta = new Vector2(parent.sizeDelta.x, 54);
            label.rectTransform.anchoredPosition = new Vector2(0, y);
            label.font = font;
            label.fontSize = size;
            label.text = value;
            label.alignment = TextAnchor.MiddleCenter;
            label.color = CyberMenu.White;
            label.raycastTarget = false;
            return label;
        }

        void LateUpdate()
        {
            var keys = Keyboard.current;
            var pad = Gamepad.current;
            if (keys?.escapeKey.wasPressedThisFrame == true || pad?.buttonEast.wasPressedThisFrame == true)
            { Close(); return; }
            if (!EventSystem.current.currentSelectedGameObject &&
                (keys?.upArrowKey.wasPressedThisFrame == true || keys?.downArrowKey.wasPressedThisFrame == true ||
                 pad?.dpad.ReadValue().sqrMagnitude > .4f || pad?.leftStick.ReadValue().sqrMagnitude > .4f))
                first.Select();
        }

        void Close()
        {
            gameObject.SetActive(false);
            Destroy(gameObject);
            back();
        }
    }
}
