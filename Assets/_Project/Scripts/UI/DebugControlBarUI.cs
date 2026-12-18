using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using ArknightsPlinko.Data;

namespace ArknightsPlinko.UI
{
    public sealed class DebugControlBarUI : MonoBehaviour
    {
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

        private void Start()
        {
            int rightInitialIndex = availableFactions != null && availableFactions.Count > 1 ? 1 : 0;
            BindFactionDropdown(leftFactionDropdown, FactionSide.Left, 0);
            BindFactionDropdown(rightFactionDropdown, FactionSide.Right, rightInitialIndex);

            BindSpeedButton(pauseButton, 0f);
            BindSpeedButton(speed1xButton, 1f);
            BindSpeedButton(speed2xButton, 2f);
            BindSpeedButton(speed4xButton, 4f);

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
                labels.Add(availableFactions[i] != null ? availableFactions[i].factionName : "None");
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
            }
        }

        private void Update()
        {
            if (Input.GetKeyDown(KeyCode.H) && panelRoot != null)
            {
                panelRoot.SetActive(!panelRoot.activeSelf);
            }
        }
    }
}
