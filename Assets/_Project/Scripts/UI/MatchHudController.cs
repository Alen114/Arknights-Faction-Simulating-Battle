using TMPro;
using UnityEngine;
using ArknightsPlinko.Core;
using ArknightsPlinko.Data;

namespace ArknightsPlinko.UI
{
    public sealed class MatchHudController : MonoBehaviour
    {
        [SerializeField] private TextMeshProUGUI leftFactionTitle;
        [SerializeField] private TextMeshProUGUI rightFactionTitle;
        [SerializeField] private TextMeshProUGUI leftBaseHpText;
        [SerializeField] private TextMeshProUGUI rightBaseHpText;
        [SerializeField] private TextMeshProUGUI leftSkillText;
        [SerializeField] private TextMeshProUGUI rightSkillText;
        [SerializeField] private TextMeshProUGUI[] leftSlotChargeTexts = new TextMeshProUGUI[4];
        [SerializeField] private TextMeshProUGUI[] rightSlotChargeTexts = new TextMeshProUGUI[4];
        [SerializeField] private TextMeshProUGUI victoryBannerText;
        [SerializeField] private GameObject victoryBannerRoot;

        private MatchEventBus _bus;
        private MatchSetupSO _setup;

        public void ConfigureReferences(
            TextMeshProUGUI leftTitle, TextMeshProUGUI rightTitle,
            TextMeshProUGUI leftHp, TextMeshProUGUI rightHp,
            TextMeshProUGUI leftSkill, TextMeshProUGUI rightSkill,
            TextMeshProUGUI[] leftSlots, TextMeshProUGUI[] rightSlots,
            GameObject victoryRoot, TextMeshProUGUI victoryText)
        {
            leftFactionTitle = leftTitle;
            rightFactionTitle = rightTitle;
            leftBaseHpText = leftHp;
            rightBaseHpText = rightHp;
            leftSkillText = leftSkill;
            rightSkillText = rightSkill;
            leftSlotChargeTexts = leftSlots;
            rightSlotChargeTexts = rightSlots;
            victoryBannerRoot = victoryRoot;
            victoryBannerText = victoryText;
        }

        public void Bind(MatchSetupSO setup, MatchEventBus bus)
        {
            Unbind();
            if (setup == null || bus == null) return;

            _setup = setup;
            _bus = bus;

            if (setup.leftFaction != null)
            {
                if (leftFactionTitle != null) leftFactionTitle.text = setup.leftFaction.factionName;
                if (leftBaseHpText != null) leftBaseHpText.text = Mathf.RoundToInt(setup.leftFaction.baseMaxHp).ToString();
                if (leftSkillText != null && setup.leftFaction.factionSkill != null)
                {
                    leftSkillText.text = FormatSkillLabel(setup.leftFaction.factionSkill.skillName, 0, setup.leftFaction.factionSkill.ballsRequired, 0f, false, 0f);
                }
                InitializeSlotLabels(leftSlotChargeTexts, setup.leftFaction);
            }

            if (setup.rightFaction != null)
            {
                if (rightFactionTitle != null) rightFactionTitle.text = setup.rightFaction.factionName;
                if (rightBaseHpText != null) rightBaseHpText.text = Mathf.RoundToInt(setup.rightFaction.baseMaxHp).ToString();
                if (rightSkillText != null && setup.rightFaction.factionSkill != null)
                {
                    rightSkillText.text = FormatSkillLabel(setup.rightFaction.factionSkill.skillName, 0, setup.rightFaction.factionSkill.ballsRequired, 0f, false, 0f);
                }
                InitializeSlotLabels(rightSlotChargeTexts, setup.rightFaction);
            }

            if (victoryBannerRoot != null) victoryBannerRoot.SetActive(false);
            if (victoryBannerText != null) victoryBannerText.text = string.Empty;

            _bus.Subscribe<BaseDamagedEvent>(OnBaseDamaged);
            _bus.Subscribe<FactionSkillStateChangedEvent>(OnSkillChanged);
            _bus.Subscribe<UnitChargeChangedEvent>(OnUnitChargeChanged);
            _bus.Subscribe<MatchEndedEvent>(OnMatchEnded);
        }

        public void Unbind()
        {
            if (_bus != null)
            {
                _bus.Unsubscribe<BaseDamagedEvent>(OnBaseDamaged);
                _bus.Unsubscribe<FactionSkillStateChangedEvent>(OnSkillChanged);
                _bus.Unsubscribe<UnitChargeChangedEvent>(OnUnitChargeChanged);
                _bus.Unsubscribe<MatchEndedEvent>(OnMatchEnded);
                _bus = null;
            }
            _setup = null;
        }

        private void OnDestroy()
        {
            Unbind();
        }

        public static string FormatSlotChargeLabel(int currentBalls, int costBalls, bool isLocked, float unlockProgress)
        {
            return isLocked
                ? "LOCK " + Mathf.RoundToInt(Mathf.Clamp01(unlockProgress) * 100f) + "%"
                : currentBalls + "/" + costBalls;
        }

        public static string FormatSkillLabel(string skillName, int currentCharge, int requiredCharge, float stackPercent, bool isActive, float remainingSeconds)
        {
            string activeTag = isActive ? " [激活 " + remainingSeconds.ToString("0.0") + "s]" : string.Empty;
            return skillName + " +" + Mathf.RoundToInt(stackPercent) + "%  (" + currentCharge + "/" + requiredCharge + ")" + activeTag;
        }

        private static void InitializeSlotLabels(TextMeshProUGUI[] labels, FactionDefinitionSO faction)
        {
            if (labels == null || faction == null || faction.roster == null) return;
            int count = Mathf.Min(labels.Length, faction.roster.Length);
            for (int i = 0; i < count; i++)
            {
                if (labels[i] == null || faction.roster[i] == null) continue;
                UnitDefinitionSO unit = faction.roster[i];
                labels[i].text = FormatSlotChargeLabel(0, unit.plinkoBallCost, unit.unlockAtSeconds > 0f, 0f);
            }
        }

        private void OnUnitChargeChanged(UnitChargeChangedEvent evt)
        {
            TextMeshProUGUI[] arr = evt.Side == FactionSide.Left ? leftSlotChargeTexts : rightSlotChargeTexts;
            if (arr == null || evt.SlotIndex < 0 || evt.SlotIndex >= arr.Length || arr[evt.SlotIndex] == null) return;
            arr[evt.SlotIndex].text = FormatSlotChargeLabel(evt.CurrentBalls, evt.CostBalls, evt.IsLocked, evt.UnlockProgress);
        }

        private void OnBaseDamaged(BaseDamagedEvent evt)
        {
            TextMeshProUGUI target = evt.Side == FactionSide.Left ? leftBaseHpText : rightBaseHpText;
            if (target != null)
            {
                target.text = Mathf.CeilToInt(Mathf.Max(0f, evt.CurrentHp)).ToString();
            }
        }

        private void OnSkillChanged(FactionSkillStateChangedEvent evt)
        {
            TextMeshProUGUI target = evt.Side == FactionSide.Left ? leftSkillText : rightSkillText;
            if (target == null || _setup == null) return;

            FactionDefinitionSO faction = evt.Side == FactionSide.Left ? _setup.leftFaction : _setup.rightFaction;
            if (faction == null || faction.factionSkill == null) return;

            target.text = FormatSkillLabel(
                faction.factionSkill.skillName,
                evt.CurrentCharge,
                evt.RequiredCharge,
                evt.StackPercent,
                evt.IsActive,
                evt.RemainingSeconds);
        }

        private void OnMatchEnded(MatchEndedEvent evt)
        {
            if (victoryBannerRoot != null) victoryBannerRoot.SetActive(true);
            if (victoryBannerText != null && _setup != null)
            {
                FactionDefinitionSO winnerFaction = evt.Winner == FactionSide.Left ? _setup.leftFaction : _setup.rightFaction;
                string winnerName = winnerFaction != null ? winnerFaction.factionName : evt.Winner.ToString();
                victoryBannerText.text = winnerName + " 获胜！";
            }
        }
    }
}
