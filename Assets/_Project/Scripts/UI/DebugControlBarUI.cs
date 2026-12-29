using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using ArknightsPlinko.Data;

namespace ArknightsPlinko.UI
{
    public sealed partial class DebugControlBarUI : MonoBehaviour
    {
        private static readonly Color SpeedNormalColor = new Color(0.14f, 0.17f, 0.22f, 1f);
        private static readonly Color SpeedActiveColor = new Color(0.18f, 0.56f, 0.78f, 1f);
        private static readonly Color PauseActiveColor = new Color(0.76f, 0.42f, 0.14f, 1f);

        [SerializeField] private GameObject panelRoot;
        [SerializeField] private MatchController controller;
        [SerializeField] private List<FactionDefinitionSO> availableFactions = new List<FactionDefinitionSO>();
        [SerializeField] private TMP_Dropdown leftFactionDropdown;
        [SerializeField] private TMP_Dropdown rightFactionDropdown;
        [SerializeField] private Button pauseButton;
        [SerializeField] private Button speed1xButton;
        [SerializeField] private Button speed2xButton;
        [SerializeField] private Button speed4xButton;
        [SerializeField] private Button restartButton;
        [SerializeField] private Button[] leftSpawnButtons = new Button[4];
        [SerializeField] private Button[] rightSpawnButtons = new Button[4];

#if UNITY_EDITOR
        public static System.Func<MatchSetupSO, MatchSetupSO> SaveEpisode;
#endif
        private float _activeScale = 1f;

        public void ConfigureReferences(
            GameObject root, MatchController matchController, List<FactionDefinitionSO> factions,
            TMP_Dropdown leftDd, TMP_Dropdown rightDd,
            Button pauseBtn, Button s1Btn, Button s2Btn, Button s4Btn, Button restartBtn,
            Button[] leftSpawns, Button[] rightSpawns)
        {
            panelRoot = root;
            controller = matchController;
            availableFactions = factions ?? new List<FactionDefinitionSO>();
            leftFactionDropdown = leftDd;
            rightFactionDropdown = rightDd;
            pauseButton = pauseBtn;
            speed1xButton = s1Btn;
            speed2xButton = s2Btn;
            speed4xButton = s4Btn;
            restartButton = restartBtn;
            leftSpawnButtons = leftSpawns;
            rightSpawnButtons = rightSpawns;
        }

        private void Awake()
        {
            // The listener lives on the canvas, outside the hidden panel.
            if (panelRoot != null && panelRoot != gameObject) panelRoot.SetActive(false);
        }

        private void Start()
        {
            if (controller != null) controller.MatchStarted += OnMatchStarted;

            BindSpeedButton(pauseButton, 0f);
            BindSpeedButton(speed1xButton, 1f);
            BindSpeedButton(speed2xButton, 2f);
            BindSpeedButton(speed4xButton, 4f);
            UpdateSpeedHighlights(1f);

            if (restartButton != null)
            {
                restartButton.onClick.RemoveAllListeners();
                restartButton.onClick.AddListener(HandleRestartClicked);
            }

            for (int i = 0; i < 4; i++)
            {
                int slot = i;
                Button leftBtn = leftSpawnButtons != null && i < leftSpawnButtons.Length ? leftSpawnButtons[i] : null;
                Button rightBtn = rightSpawnButtons != null && i < rightSpawnButtons.Length ? rightSpawnButtons[i] : null;
                BindSpawnButton(leftBtn, FactionSide.Left, slot);
                BindSpawnButton(rightBtn, FactionSide.Right, slot);
            }
        }

        private void BindFactionDropdown(TMP_Dropdown dropdown, FactionSide side, int initialIndex)
        {
            if (dropdown == null || availableFactions == null || availableFactions.Count == 0) return;

            dropdown.ClearOptions();
            List<string> labels = new List<string>(availableFactions.Count);
            for (int i = 0; i < availableFactions.Count; i++)
            {
                labels.Add(FactionLabel(availableFactions[i]));
            }

            dropdown.AddOptions(labels);
            dropdown.SetValueWithoutNotify(Mathf.Clamp(initialIndex, 0, availableFactions.Count - 1));
            dropdown.RefreshShownValue();

            dropdown.onValueChanged.RemoveAllListeners();
            dropdown.onValueChanged.AddListener(index =>
            {
                if (controller != null && availableFactions != null && index >= 0 && index < availableFactions.Count)
                {
                    controller.SelectFactionAndRestart(side, availableFactions[index]);
                    UpdateSpeedHighlights(1f);
                }
            });
        }

        private void BindSpeedButton(Button btn, float scale)
        {
            if (btn == null) return;
            btn.onClick.RemoveAllListeners();
            btn.onClick.AddListener(() =>
            {
                if (controller != null)
                {
                    controller.SetTimeScale(scale);
                    UpdateSpeedHighlights(scale);
                }
            });
        }

        private void BindSpawnButton(Button btn, FactionSide side, int slotIndex)
        {
            if (btn == null) return;
            btn.onClick.RemoveAllListeners();
            btn.onClick.AddListener(() =>
            {
                if (controller != null)
                {
                    controller.ManualSpawnUnit(side, slotIndex);
                }
            });
        }

        private void HandleRestartClicked()
        {
            if (controller != null)
            {
                controller.RestartMatch();
                UpdateSpeedHighlights(1f);
            }
        }

        private void UpdateSpeedHighlights(float scale)
        {
            _activeScale = scale;
            ApplyButtonTint(pauseButton, Mathf.Approximately(_activeScale, 0f) ? PauseActiveColor : SpeedNormalColor);
            ApplyButtonTint(speed1xButton, Mathf.Approximately(_activeScale, 1f) ? SpeedActiveColor : SpeedNormalColor);
            ApplyButtonTint(speed2xButton, Mathf.Approximately(_activeScale, 2f) ? SpeedActiveColor : SpeedNormalColor);
            ApplyButtonTint(speed4xButton, Mathf.Approximately(_activeScale, 4f) ? SpeedActiveColor : SpeedNormalColor);
        }

        private static void ApplyButtonTint(Button btn, Color tint)
        {
            if (btn == null) return;
            Image img = btn.targetGraphic as Image;
            if (img != null) img.color = tint;
        }

        private void Update()
        {
            if (_tuneRoot != null && Input.GetKeyDown(KeyCode.Escape)) { CloseTuning(); return; }
            if (Input.GetKeyDown(KeyCode.H) && panelRoot != null)
            {
                TogglePanel();
            }
        }
    }
}
