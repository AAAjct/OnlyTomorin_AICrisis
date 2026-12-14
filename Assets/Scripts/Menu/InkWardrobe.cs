using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Rendering.Universal;

namespace TomorinTrial
{
    public sealed partial class InkMainMenu
    {
        [SerializeField] GameObject wardrobeModel;
        [SerializeField] Button wardrobeButton;
        RectTransform wardrobePanel;
        Button wardrobeFirst;
        readonly List<(Button button, Text caption, TrialOutfit mask, TrialOutfit value)> wardrobeChoices = new();
        GameObject wardrobeStage;
        Transform wardrobeVisual, wardrobeInitialSword, wardrobeBingYan, wardrobeEmber;
        TrialRig wardrobeRig;
        RenderTexture wardrobeTexture;
        Material[] wardrobeMaterials;

        void InstallWardrobeEntry()
        {
            if (wardrobeButton) return;
            var settingsRect = (RectTransform)options.transform;
            var quitRect = (RectTransform)quit.transform;
            Vector2 position = quitRect.anchoredPosition;
            Vector2 size = settingsRect.sizeDelta;
            wardrobeButton = Button(home, "装扮", position.x, -position.y, size.x, size.y, "");
            wardrobeButton.transform.SetSiblingIndex(options.transform.GetSiblingIndex() + 1);
            quitRect.anchoredPosition += position - settingsRect.anchoredPosition;
        }

        void OpenWardrobe()
        {
            if (!wardrobePanel) BuildWardrobe();
            Show(wardrobePanel);
            RefreshWardrobe(TrialAppearance.Saved);
            ClearSelection();
        }

        void CloseWardrobe()
        {
            CyberMenu.Close(wardrobePanel.gameObject, () => Show(home));
        }

        void BuildWardrobe()
        {
            wardrobePanel = Panel("Wardrobe", root, 0, 0, 0, 0, CyberMenu.Shade);
            Stretch(wardrobePanel);
            var card = Panel("Wardrobe card", wardrobePanel, 0, 0, 1120, 680, CyberMenu.Surface);
            card.anchorMin = card.anchorMax = card.pivot = new Vector2(.5f,.5f);
            card.GetComponent<Image>().raycastTarget = true;
            CyberMenu.Background(card);
            Label(card, "装扮", 618, 44, 420, 56, 46, CyberMenu.White).font = CyberMenu.Brush;
            Line(card, 620, 116, 444, 1, CyberMenu.Tile);
            Line(card, 620, 116, 58, 2, CyberMenu.Pink);
            var preview = Rect("Tomorin preview area", card, new Vector2(32,34), new Vector2(570,612));
            var previewImage = Rect("Live Tomorin preview", preview, Vector2.zero, Vector2.zero);
            previewImage.pivot = new Vector2(.5f,.5f);
            Stretch(previewImage);
            var image = previewImage.gameObject.AddComponent<RawImage>();
            image.raycastTarget = false;
            if (wardrobeModel) BuildWardrobePreview(image);
            else
            {
                image.enabled = false;
                Label(preview, "主角模型不可用", 0, 0, 518, 566, 20, CyberMenu.Muted, TextAnchor.MiddleCenter);
            }

            foreach (int x in new[] { 0, 568 })
            {
                Line(preview, x, 0, 2, 36, CyberMenu.Cyan);
                Line(preview, x, 576, 2, 36, CyberMenu.Cyan);
                Line(preview, x == 0 ? 0 : 534, 0, 36, 2, CyberMenu.Cyan);
                Line(preview, x == 0 ? 0 : 534, 610, 36, 2, CyberMenu.Cyan);
            }
            var hat = WardrobeRow(card, "斗笠", 150, TrialOutfit.Hat, ("佩戴", TrialOutfit.Hat), ("不佩戴", TrialOutfit.None));
            var sword = WardrobeRow(card, "剑", 258, TrialOutfit.Swords, ("初始", TrialOutfit.InitialSword), ("冰焰", TrialOutfit.BingYan));
            var mask = WardrobeRow(card, "口罩", 366, TrialOutfit.Mask, ("佩戴", TrialOutfit.Mask), ("不佩戴", TrialOutfit.None));
            var done = MenuChoice(card, "返回", 854, 594, 210, CloseWardrobe);
            Button[][] rows = {hat, sword, mask, new[] {done}};
            for (int row = 0; row < rows.Length; row++)
            {
                var current = rows[row];
                var above = rows[(row + rows.Length - 1) % rows.Length];
                var below = rows[(row + 1) % rows.Length];
                for (int column = 0; column < current.Length; column++)
                    SetDirectionalNavigation(current[column],
                        up:above[Mathf.Min(column,above.Length-1)], down:below[Mathf.Min(column,below.Length-1)],
                        left:current[(column+current.Length-1)%current.Length], right:current[(column+1)%current.Length]);
            }
            wardrobeFirst = hat[0];
        }

        Button[] WardrobeRow(RectTransform card, string part, int y, TrialOutfit mask,
            params (string label, TrialOutfit value)[] choices)
        {
            Label(card, part, 620, y, 450, 32, 27, CyberMenu.White).font = CyberMenu.Brush;
            var buttons = new Button[choices.Length];
            for (int i = 0; i < choices.Length; i++)
            {
                var choice = choices[i];
                var button = MenuChoice(card, choice.label, 620+i*234, y+38, 210, () =>
                {
                    var outfit = (TrialAppearance.Saved & ~mask) | choice.value;
                    TrialAppearance.Saved = outfit;
                    RefreshWardrobe(outfit);
                });
                buttons[i] = button;
                wardrobeChoices.Add((button, button.GetComponentInChildren<Text>(), mask, choice.value));
            }
            return buttons;
        }

        Button MenuChoice(RectTransform card, string caption, int x, int y, int width, UnityEngine.Events.UnityAction click)
        {
            var rect = Panel(caption, card, x, y, width, 52, CyberMenu.Tile);
            var image = rect.GetComponent<Image>();
            image.raycastTarget = true;
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            CyberMenu.Stroke(image);
            rect.gameObject.AddComponent<TrialSettingsFocus>();
            Label(rect, caption, 0, 0, width, 52, 27, CyberMenu.White, TextAnchor.MiddleCenter).font = CyberMenu.Brush;
            button.onClick.AddListener(click);
            return button;
        }

        void RefreshWardrobe(TrialOutfit outfit)
        {
            foreach (var choice in wardrobeChoices)
            {
                bool selected = (outfit & choice.mask) == choice.value;
                choice.caption.color = selected ? CyberMenu.Cyan : CyberMenu.White;
                choice.caption.text = (selected ? "●  " : "") + choice.button.name;
            }
            if (!wardrobeVisual) return;

            TrialAppearance.ApplyAccessories(wardrobeVisual, outfit);
            var sword = outfit & TrialOutfit.Swords;
            wardrobeInitialSword.gameObject.SetActive(sword == TrialOutfit.InitialSword);
            wardrobeBingYan.gameObject.SetActive(sword == TrialOutfit.BingYan);
            if (wardrobeEmber) wardrobeEmber.gameObject.SetActive(sword == TrialOutfit.BingYan);
            wardrobeRig.SetWeapon(sword == TrialOutfit.BingYan ? wardrobeBingYan : wardrobeInitialSword);
            wardrobeRig.SetOffhand(sword == TrialOutfit.InitialSword ? null : wardrobeEmber);
            wardrobeRig.PreviewSwordLocomotion(0, 0, 0);
        }

        void BuildWardrobePreview(RawImage image)
        {
            // Keep preview geometry outside the menu camera's far plane.
            wardrobeStage = new GameObject("Wardrobe preview stage");
            wardrobeStage.transform.SetParent(transform,false);
            wardrobeStage.transform.position = new Vector3(0, 0, -1200);
            var actor = wardrobeStage.transform;
            wardrobeVisual = Instantiate(wardrobeModel, actor, false).transform;
            foreach (var animator in wardrobeVisual.GetComponentsInChildren<Animator>()) animator.enabled = false;
            foreach (var collider in wardrobeVisual.GetComponentsInChildren<Collider>()) collider.enabled = false;
            var skins = wardrobeVisual.GetComponentsInChildren<SkinnedMeshRenderer>();
            TrialAppearance.FitModel(wardrobeVisual, skins.Length > 0 ? skins : wardrobeVisual.GetComponentsInChildren<Renderer>());
            wardrobeRig = wardrobeStage.AddComponent<TrialRig>();
            wardrobeRig.Initialize(null, wardrobeVisual);
            var hand = wardrobeRig.RightHand ? wardrobeRig.RightHand : wardrobeVisual;
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            wardrobeMaterials = new[]
            {
                PreviewMaterial(shader, new Color(.58f,.66f,.73f)),
                PreviewMaterial(shader, new Color(.52f,.32f,.12f)),
                PreviewMaterial(shader, new Color(.92f,.75f,.42f))
            };
            wardrobeInitialSword = TrialWorld.Sword(hand, wardrobeMaterials[0], wardrobeMaterials[1], wardrobeMaterials[2], false, TrialOutfit.InitialSword);
            wardrobeBingYan = TrialWorld.Sword(hand, wardrobeMaterials[0], wardrobeMaterials[1], wardrobeMaterials[2], false);
            wardrobeEmber = Instantiate(Resources.Load<GameObject>("Trial/Models/EmberRelic"),actor,false).transform;

            Instantiate(Resources.Load<GameObject>("UI/GroveStage"), actor, false);

            var light = new GameObject("Wardrobe light").AddComponent<Light>();
            light.transform.SetParent(actor, false);
            light.transform.localRotation = Quaternion.Euler(33, 202, 0);
            light.type = LightType.Directional;
            light.intensity = 1.45f;
            light.shadows = LightShadows.None;

            var rim = new GameObject("Lantern rim").AddComponent<Light>();
            rim.transform.SetParent(actor, false);
            rim.transform.localPosition = new Vector3(-1.1f, 1.8f, -.85f);
            rim.type = LightType.Point;
            rim.color = new Color(1, .65f, .35f);
            rim.range = 3.5f;
            rim.intensity = 4;
            wardrobeTexture = new RenderTexture(840, 900, 24) { name = "Wardrobe preview", antiAliasing = 1 };
            var camera = new GameObject("Wardrobe camera").AddComponent<Camera>();
            camera.transform.SetParent(actor, false);
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(.06f,.16f,.21f);
            camera.nearClipPlane = .1f;
            camera.farClipPlane = 50;
            camera.allowHDR = true;
            camera.GetUniversalAdditionalCameraData().renderPostProcessing = true;
            camera.targetTexture = wardrobeTexture;
            image.texture = wardrobeTexture;
            image.raycastTarget = true;
            image.gameObject.AddComponent<InkPreviewOrbit>().Configure(camera, actor);
            var fit = image.gameObject.AddComponent<AspectRatioFitter>();
            fit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            fit.aspectRatio = (float)wardrobeTexture.width / wardrobeTexture.height;
        }

        static Material PreviewMaterial(Shader shader, Color color)
        {
            var material = new Material(shader);
            material.SetColor("_BaseColor",color);
            return material;
        }

        void ReleaseWardrobePreview()
        {
            if (wardrobeTexture) Destroy(wardrobeTexture);
            if (wardrobeMaterials != null)
                foreach (var material in wardrobeMaterials) Destroy(material);
        }
    }
}
