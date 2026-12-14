using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;

namespace TomorinTrial
{
    static class CyberMenu
    {
        public static Font Brush => Resources.Load<Font>("UI/MaShanZheng-Regular");

        public static void Background(RectTransform parent)
        {
            var image = new GameObject("Ink landscape", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
            var rect = image.rectTransform;
            rect.SetParent(parent, false);
            rect.SetAsFirstSibling();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            image.texture = Resources.Load<Texture2D>("UI/MoonlitPanel");
            image.raycastTarget = false;
        }

        public static void Stroke(Image image)
        {
            image.sprite = Resources.Load<Sprite>("UI/InkStroke");
            image.color = new Color32(27, 65, 73, 218);
        }

        public static void Close(GameObject panel, System.Action finish)
        {
            if (!panel.TryGetComponent<CanvasGroup>(out var group)) group = panel.AddComponent<CanvasGroup>();
            if (!group.interactable) return;
            group.interactable = false;
            DOVirtual.Float(1, 0, .16f, v => group.alpha = v)
                .SetEase(Ease.InSine).SetUpdate(true).SetLink(panel, LinkBehaviour.KillOnDisable)
                .OnKill(() =>
                {
                    if (!group) return;
                    group.alpha = 1;
                    group.interactable = true;
                })
                .OnComplete(finish.Invoke);
        }

        public static void SlidePanel(CanvasGroup group, RectTransform card, bool show, System.Action closed = null)
        {
            DOTween.Kill(group);
            if (show && !group.gameObject.activeSelf)
            {
                group.alpha = 0;
                group.gameObject.SetActive(true);
            }
            group.interactable = show;
            group.blocksRaycasts = show;
            void Apply(float progress)
            {
                group.alpha = progress;
                card.anchoredPosition = Vector2.down * (18 * (1 - progress));
            }
            Apply(group.alpha);
            DOVirtual.Float(group.alpha, show ? 1 : 0, show ? .21f : .16f, Apply)
                .SetTarget(group).SetUpdate(true).SetLink(group.gameObject, LinkBehaviour.KillOnDisable)
                .SetEase(show ? Ease.OutCubic : Ease.InSine)
                .OnComplete(() =>
                {
                    if (show) return;
                    if (closed == null) group.gameObject.SetActive(false);
                    else closed();
                });
        }

        public static void Click(Button button, AudioSource source, System.Action finish = null)
        {
            source.PlayOneShot(Resources.Load<AudioClip>("UI/MenuClick"), .72f * TrialPreferences.AudioLevel(0));
            Press(button, finish);
        }

        public static void Press(Button button, System.Action finish = null)
        {
            var rect = (RectTransform)button.transform;
            DOTween.Kill(button);
            var origin = rect.anchoredPosition;
            var center = rect.rect.center;
            void Scale(float value)
            {
                rect.localScale = Vector3.one * value;
                rect.anchoredPosition = origin + center * (1 - value);
            }
            DOTween.Sequence().SetTarget(button).SetLink(button.gameObject, LinkBehaviour.KillOnDisable).SetUpdate(true)
                .Append(DOVirtual.Float(1, .94f, .055f, Scale).SetEase(Ease.OutQuad))
                .Append(DOVirtual.Float(.94f, 1, .095f, Scale).SetEase(Ease.OutBack))
                .OnKill(() => { if (rect) Scale(1); })
                .OnComplete(() => finish?.Invoke());
        }

        public static AudioSource NavigationSound(GameObject owner, string clip)
        {
            var source = owner.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.clip = Resources.Load<AudioClip>("UI/" + clip);
            return source;
        }

        public static readonly Color Veil = new(.01f,.02f,.055f,.36f);
        public static readonly Color Glass = new Color32(9,15,28,211);
        public static readonly Color Shade = new(.01f,.02f,.055f,.88f);
        public static readonly Color Surface = new Color32(9,15,28,255);
        public static readonly Color Tile = new Color32(21,43,54,205);
        public static readonly Color Hover = new Color32(23,101,109,255);
        public static readonly Color Cyan = new Color32(114,229,212,255);
        public static readonly Color Pink = new Color32(255,119,94,255);
        public static readonly Color White = new Color32(247,237,211,255);
        public static readonly Color Muted = new Color32(144,175,199,255);
    }
}
