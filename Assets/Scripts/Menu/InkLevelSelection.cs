using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace TomorinTrial
{
    [Unity.Scripting.LifecycleManagement.AutoStaticsCleanup]
    public sealed partial class InkMainMenu
    {
        Button[] networkDifficulty;
        Text networkDifficultyHint;
        RectTransform networkLevels;
        Button closeNetworkLevels;
        bool NetworkLevelsOpen => networkLevels && networkLevels.gameObject.activeSelf;
        List<(TrialLevel level, Button button, Text caption)> networkLevelRows;
        static readonly TrialDifficulty[] Difficulties = {TrialDifficulty.Easy, TrialDifficulty.Normal, TrialDifficulty.Hard};

        void BuildNetworkLevels()
        {
            networkLevels = Panel("Network levels", root, 0, 0, 1600, 900, new Color(.03f,.04f,.04f,.7f));
            Stretch(networkLevels);
            var card = Panel("Room level selection", networkLevels, 0, 0, 900, 830, Paper);
            card.anchorMin = card.anchorMax = card.pivot = new Vector2(.5f,.5f);
            card.anchoredPosition = Vector2.zero;
            TrialModalBackdrop.Bind(networkLevels, card, CloseNetworkLevels);
            Line(card, 0, 0, 3, 830, Red);
            Label(card, "联机关卡", 32, 20, 820, 58, 32, Ink);
            networkDifficulty = BuildDifficultyButtons(card, 24, 82, 155, difficulty =>
            {
                manager.SelectDifficulty(difficulty);
                RefreshNetworkLevels();
            });
            networkDifficultyHint = Label(card, "", 550, 82, 320, 48, 15, Grey);
            var scroll = BuildLevelScroll(card, 24, 150, 852, 586);
            networkLevelRows = BuildLevelRows(scroll, 828, level =>
            {
                manager.SelectLevel(level);
                RefreshNetwork();
                CloseNetworkLevels();
            });
            closeNetworkLevels = Button(card, "返回", 24, 766, 220, 48, "←");
            closeNetworkLevels.onClick.AddListener(CloseNetworkLevels);
            WireDifficultyNavigation(networkDifficulty, closeNetworkLevels, networkLevelRows[0].button);
            for (int i = 0; i < networkLevelRows.Count; i++)
                SetDirectionalNavigation(networkLevelRows[i].button,
                    up:i>0?networkLevelRows[i-1].button:networkDifficulty[0],
                    down:i+1<networkLevelRows.Count?networkLevelRows[i+1].button:closeNetworkLevels);
            SetDirectionalNavigation(closeNetworkLevels, up:networkLevelRows[networkLevelRows.Count-1].button, down:networkDifficulty[0]);
            networkLevels.gameObject.SetActive(false);
        }

        void OpenNetworkLevels()
        {
            if (!networkLevels) BuildNetworkLevels();
            RefreshNetworkLevels();
            networkLevels.gameObject.SetActive(true);
            networkLevels.SetAsLastSibling();
            ClearSelection();
        }

        void CloseNetworkLevels()
        {
            if (!NetworkLevelsOpen) return;
            networkLevels.gameObject.SetActive(false);
            ClearSelection();
        }

        void RefreshNetworkLevels()
        {
            if (!networkLevels) return;
            RefreshDifficultyButtons(networkDifficulty, networkDifficultyHint, manager.SelectedDifficulty, true);
            foreach (var row in networkLevelRows)
            {
                row.caption.text = (row.level == manager.SelectedLevel ? "●  " : "") + TrialChampionCatalog.LevelName(row.level);
            }
        }

        Button[] BuildDifficultyButtons(RectTransform card, int x, int y, int width, UnityAction<TrialDifficulty> select)
        {
            var buttons = new Button[Difficulties.Length];
            for (int i = 0; i < buttons.Length; i++)
            {
                var difficulty = Difficulties[i];
                buttons[i] = Button(card, TrialDifficultySettings.Label(difficulty), x+i*(width+15), y, width, 44, "");
                buttons[i].onClick.AddListener(() => select(difficulty));
            }
            return buttons;
        }

        void RefreshDifficultyButtons(Button[] buttons, Text hint, TrialDifficulty difficulty, bool editable)
        {
            for (int i = 0; i < buttons.Length; i++)
            {
                buttons[i].interactable = editable;
                buttons[i].GetComponentInChildren<Text>().text = (Difficulties[i]==difficulty ? "● " : "") +
                    TrialDifficultySettings.Label(Difficulties[i]);
            }
            hint.text = !editable ? "由房主选择关卡和难度" : difficulty switch
            {
                TrialDifficulty.Easy => "敌人生命 75% · 伤害 70%",
                TrialDifficulty.Hard => "敌人生命 130% · 伤害 130%",
                _ => "敌人生命与伤害 100%"
            };
        }

        void WireDifficultyNavigation(Button[] buttons, Selectable up, Selectable down, Selectable leftColumn = null)
        {
            for (int i = 0; i < buttons.Length; i++)
                SetDirectionalNavigation(buttons[i], up:up, down:down,
                    left:i==0 && leftColumn ? leftColumn : buttons[(i+buttons.Length-1)%buttons.Length],
                    right:buttons[(i+1)%buttons.Length]);
        }

        ScrollRect BuildLevelScroll(RectTransform card, int x, int y, int width, int height)
        {
            var viewport = Panel("Level viewport", card, x, y, width-24, height, Color.clear);
            viewport.GetComponent<Image>().raycastTarget = true;
            viewport.gameObject.AddComponent<RectMask2D>();
            var content = Rect("Level rows", viewport, Vector2.zero, Vector2.zero);
            content.anchorMax = Vector2.one;
            var scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = viewport;
            scroll.content = content;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 14;
            var track = Panel("Level scrollbar", card, x+width-14, y, 14, height, new Color(.13f,.14f,.13f,.10f));
            track.GetComponent<Image>().raycastTarget = true;
            var handle = Panel("Level scroll handle", track, 0, 0, 0, 0, Red);
            Stretch(handle);
            handle.offsetMin = new Vector2(2,2);
            handle.offsetMax = new Vector2(-2,-2);
            var scrollbar = track.gameObject.AddComponent<Scrollbar>();
            scrollbar.direction = Scrollbar.Direction.BottomToTop;
            scrollbar.handleRect = handle;
            scrollbar.targetGraphic = handle.GetComponent<Image>();
            scrollbar.navigation = new Navigation {mode=Navigation.Mode.None};
            scroll.verticalScrollbar = scrollbar;
            return scroll;
        }

        List<(TrialLevel level, Button button, Text caption)> BuildLevelRows(ScrollRect scroll, int width,
            UnityAction<TrialLevel> select)
        {
            const int step = 106;
            var rows = new List<(TrialLevel level, Button button, Text caption)>();
            Add(TrialLevel.BigFish, "从木桥尽头跃入水域，迎战大肥鱼。");
            scroll.content.sizeDelta = new Vector2(0, rows.Count*step);
            return rows;

            void Add(TrialLevel level, string description)
            {
                var button = Button(scroll.content, TrialChampionCatalog.LevelName(level), 0, rows.Count*step, width, 98, "");
                button.GetComponent<InkButtonMotion>().PreserveLayout = true;
                var title = button.GetComponentInChildren<Text>();
                var number = Label(button.transform, (rows.Count+1).ToString("00"), 20, 26, 60, 40, 19, Red, TextAnchor.MiddleCenter);
                number.fontStyle = FontStyle.Bold;
                Place(title.rectTransform, 94, 8, width-122, 34);
                title.fontSize = 24;
                Label(button.transform, description, 94, 49, width-122, 40, 16, Grey);
                Line(button.transform, 28, 97, width-56, 1, new Color(.13f,.14f,.13f,.12f));
                var rect = (RectTransform)button.transform;
                TrialMenuLayout.StretchContents(rect);
                rect.anchorMax = Vector2.one;
                rect.sizeDelta = new Vector2(0, 98);
                button.gameObject.AddComponent<InkLevelRowFocus>().Scroll = scroll;
                button.onClick.AddListener(() => select(level));
                rows.Add((level, button, title));
            }
        }
    }
}
