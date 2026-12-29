using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using ArknightsPlinko.Data;

namespace ArknightsPlinko.UI
{
    public sealed partial class DebugControlBarUI
    {
        private readonly List<MatchSetupSO> _episodes = new List<MatchSetupSO>();
        private readonly Dictionary<FactionDefinitionSO, string> _prefix = new Dictionary<FactionDefinitionSO, string>();
        private List<FactionDefinitionSO> _templates;
        private TMP_Dropdown _episode;
        private TMP_Text _status;
        private MatchSetupSO _selected;
        private Button _load;

        private void OnDestroy()
        {
            if (controller != null) controller.MatchStarted -= OnMatchStarted;
        }

        public void TogglePanel()
        {
            if (_tuneRoot != null) CloseTuning();
            if (panelRoot == null || panelRoot == gameObject) return;
            if (panelRoot.activeSelf)
            {
                // TMP creates a separate canvas blocker while an option list is open.
                foreach (var dropdown in panelRoot.GetComponentsInChildren<TMP_Dropdown>(true))
                    if (dropdown.IsExpanded) dropdown.Hide();
                panelRoot.SetActive(false);
                return;
            }
            if (controller != null && leftFactionDropdown != null && restartButton != null)
            {
                if (_episode == null) CreateEpisodeRow();
                RefreshChoices(controller.ActiveSetup ?? controller.DefaultSetup);
            }
            panelRoot.SetActive(true);
        }

        private void OnMatchStarted(MatchSetupSO setup)
        {
            CloseTuning(false);
            UpdateSpeedHighlights(1f);
            if (_episode != null && panelRoot.activeSelf) RefreshChoices(setup);
        }

        // Keep the existing 15 controls at their original size. The preset row
        // occupies a separate strip immediately above them, only while H is open.
        private void CreateEpisodeRow()
        {
            _templates = new List<FactionDefinitionSO>(availableFactions);
            var row = new GameObject("EpisodeRow", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            row.transform.SetParent(panelRoot.transform, false);
            row.GetComponent<LayoutElement>().ignoreLayout = true;
            var rt = (RectTransform)row.transform;
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(1f, 2f);
            rt.offsetMin = new Vector2(0f, 3f);
            rt.offsetMax = new Vector2(0f, 3f);
            row.GetComponent<Image>().color = new Color(.045f, .058f, .080f, .94f);
            var layout = row.AddComponent<HorizontalLayoutGroup>();
            layout.padding = new RectOffset(8, 8, 5, 5);
            layout.spacing = 6f;
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandHeight = true;
            layout.childForceExpandWidth = false;
            _episode = Instantiate(leftFactionDropdown, rt, false);
            _episode.name = "EpisodeDropdown";
            var size = _episode.GetComponent<LayoutElement>();
            size.preferredWidth = 545f;
            size.flexibleWidth = 1f;
            _episode.onValueChanged = new TMP_Dropdown.DropdownEvent();
            _episode.onValueChanged.AddListener(index =>
            {
                if (index >= 0 && index < _episodes.Count) _selected = _episodes[index];
            });
            _load = AddAction(rt, "LoadEpisode", "加载对局", () =>
            {
                if (_selected != null && !controller.StartMatch(_selected))
                    _status.text = "配置无效，已保留当前对局";
            });
            AddAction(rt, "TuneMatch", "数值调整", OpenTuning);
#if UNITY_EDITOR
            AddAction(rt, "SaveEpisode", "另存为新一期", () =>
            {
                try
                {
                    if (SaveEpisode == null || controller.ActiveSetup == null)
                    {
                        _status.text = "未找到可保存的对局";
                        return;
                    }
                    var saved = SaveEpisode(controller.PlayingSetup);
                    if (saved != null && controller.StartMatch(saved))
                        _status.text = $"已另存并载入  {saved.EpisodeLabel}";
                }
                catch (Exception e)
                {
                    _status.text = "保存失败，请检查 Console";
                    Debug.LogException(e);
                }
            });
#endif
            _status = Instantiate(_episode.captionText, rt, false);
            _status.name = "ActiveEpisode";
            _status.alignment = TextAlignmentOptions.MidlineLeft;
            _status.color = new Color(.88f, .92f, .97f);
            _status.enableWordWrapping = false;
            _status.overflowMode = TextOverflowModes.Ellipsis;
            var statusSize = _status.gameObject.AddComponent<LayoutElement>();
            statusSize.preferredWidth = 450f;
            statusSize.flexibleWidth = 1f;
        }

        private Button AddAction(Transform row, string key, string title, UnityEngine.Events.UnityAction action)
        {
            Button button = Instantiate(restartButton, row, false);
            button.name = key;
            button.GetComponentInChildren<TMP_Text>(true).text = title;
            var layout = button.GetComponent<LayoutElement>();
            layout.preferredWidth = 156f;
            layout.flexibleWidth = 0f;
            button.onClick = new Button.ButtonClickedEvent();
            button.onClick.AddListener(action);
            return button;
        }

        private void RefreshChoices(MatchSetupSO current)
        {
            _episodes.Clear();
            _prefix.Clear();
            foreach (var setup in Resources.LoadAll<MatchSetupSO>("Episodes"))
                if (setup.episodeNumber > 0 && setup.leftFaction != null && setup.rightFaction != null)
                    _episodes.Add(setup);
            // A just-created asset may not be visible to Resources until the next refresh.
            if (current != null && current.episodeNumber > 0 && !_episodes.Exists(x => x.episodeNumber == current.episodeNumber))
                _episodes.Add(current);
            _episodes.Sort((a, b) => a.episodeNumber.CompareTo(b.episodeNumber));
            availableFactions = new List<FactionDefinitionSO>();
            var names = new List<string>();
            foreach (var ep in _episodes)
            {
                names.Add(ep.EpisodeLabel);
                AddFaction(ep.leftFaction, $"EP{ep.episodeNumber:D2} 左");
                AddFaction(ep.rightFaction, $"EP{ep.episodeNumber:D2} 右");
            }
            foreach (var f in _templates)
                if (f != null && !availableFactions.Exists(x => x.factionId == f.factionId))
                    AddFaction(f, "模板");
            if (current != null)
            {
                AddFaction(current.leftFaction, "当前左");
                AddFaction(current.rightFaction, "当前右");
            }
            BindFactionDropdown(leftFactionDropdown, FactionSide.Left, availableFactions.IndexOf(current?.leftFaction));
            BindFactionDropdown(rightFactionDropdown, FactionSide.Right, availableFactions.IndexOf(current?.rightFaction));
            _episode.ClearOptions();
            _episode.AddOptions(names);
            _selected = _episodes.Find(x => x.episodeNumber == current?.episodeNumber);
            bool mixed = _selected == null || _selected.leftFaction != current.leftFaction ||
                _selected.rightFaction != current.rightFaction;
            if (_selected == null && _episodes.Count > 0) _selected = _episodes[0];
            _episode.SetValueWithoutNotify(Mathf.Max(0, _episodes.IndexOf(_selected)));
            _episode.RefreshShownValue();
            _episode.interactable = _load.interactable = _selected != null;
            _status.text = mixed ? "当前为临时组合" : "当前  " + _selected.EpisodeLabel;
        }

        private void AddFaction(FactionDefinitionSO faction, string prefix)
        {
            if (faction == null || _prefix.ContainsKey(faction)) return;
            _prefix.Add(faction, prefix);
            availableFactions.Add(faction);
        }

        private string FactionLabel(FactionDefinitionSO faction)
        {
            return _prefix.TryGetValue(faction, out string prefix) ? prefix + "  " + faction.factionName : faction.factionName;
        }
    }
}
