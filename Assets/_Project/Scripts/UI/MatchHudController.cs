using TMPro;
using UnityEngine;
using UnityEngine.UI;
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

        [Header("增强视觉绑定（可选）")]
        [SerializeField] private TextMeshProUGUI leftSupplyText;
        [SerializeField] private TextMeshProUGUI rightSupplyText;
        [SerializeField] private Image[] leftSkillSegments = new Image[10];
        [SerializeField] private Image[] rightSkillSegments = new Image[10];
        [SerializeField] private Image leftFlagshipImage;
        [SerializeField] private Image rightFlagshipImage;
        [SerializeField] private Image leftAccentStrip;
        [SerializeField] private Image rightAccentStrip;

        private MatchEventBus _bus;
        private MatchSetupSO _setup;
        private Color _leftThemeColor = new Color(0.56f, 0.72f, 0.30f, 1f);
        private Color _rightThemeColor = new Color(0.95f, 0.62f, 0.20f, 1f);

        private static readonly Color SegmentEmptyColor = new Color(0.20f, 0.23f, 0.27f, 0.9f);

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

        public void ConfigureEnhancedReferences(
            TextMeshProUGUI leftSupply, TextMeshProUGUI rightSupply,
            Image[] leftSegments, Image[] rightSegments,
            Image leftFlagship, Image rightFlagship,
            Image leftAccent, Image rightAccent)
        {
            leftSupplyText = leftSupply;
            rightSupplyText = rightSupply;
            leftSkillSegments = leftSegments;
            rightSkillSegments = rightSegments;
            leftFlagshipImage = leftFlagship;
            rightFlagshipImage = rightFlagship;
            leftAccentStrip = leftAccent;
            rightAccentStrip = rightAccent;
        }

        public void Bind(MatchSetupSO setup, MatchEventBus bus)
        {
            Unbind();
            if (setup == null || bus == null) return;

            _setup = setup;
            _bus = bus;

            if (setup.leftFaction != null)
            {
                _leftThemeColor = setup.leftFaction.themeColor;
                if (leftFactionTitle != null) leftFactionTitle.text = setup.leftFaction.factionName;
                if (leftBaseHpText != null) leftBaseHpText.text = Mathf.RoundToInt(setup.leftFaction.baseMaxHp).ToString();
                if (leftAccentStrip != null) leftAccentStrip.color = _leftThemeColor;
                ApplyFlagshipSprite(leftFlagshipImage, setup.leftFaction);
                if (leftSkillText != null && setup.leftFaction.factionSkill != null)
                {
                    leftSkillText.text = FormatSkillLabel(setup.leftFaction.factionSkill.skillName, 0, setup.leftFaction.factionSkill.ballsRequired, 0f, false, 0f);
                }
                UpdateSegments(leftSkillSegments, 0, 10, false, _leftThemeColor);
                InitializeSlotLabels(leftSlotChargeTexts, setup.leftFaction);
                if (leftSupplyText != null && setup.plinkoConfig != null)
                {
                    leftSupplyText.text = "SUPPLY " + setup.plinkoConfig.upperInitialSupply + "/" + setup.plinkoConfig.maxTotalBallsPerSide;
                }
            }

            if (setup.rightFaction != null)
            {
                _rightThemeColor = setup.rightFaction.themeColor;
                if (rightFactionTitle != null) rightFactionTitle.text = setup.rightFaction.factionName;
                if (rightBaseHpText != null) rightBaseHpText.text = Mathf.RoundToInt(setup.rightFaction.baseMaxHp).ToString();
                if (rightAccentStrip != null) rightAccentStrip.color = _rightThemeColor;
                ApplyFlagshipSprite(rightFlagshipImage, setup.rightFaction);
                if (rightSkillText != null && setup.rightFaction.factionSkill != null)
                {
                    rightSkillText.text = FormatSkillLabel(setup.rightFaction.factionSkill.skillName, 0, setup.rightFaction.factionSkill.ballsRequired, 0f, false, 0f);
                }
                UpdateSegments(rightSkillSegments, 0, 10, false, _rightThemeColor);
                InitializeSlotLabels(rightSlotChargeTexts, setup.rightFaction);
                if (rightSupplyText != null && setup.plinkoConfig != null)
                {
                    rightSupplyText.text = "SUPPLY " + setup.plinkoConfig.upperInitialSupply + "/" + setup.plinkoConfig.maxTotalBallsPerSide;
                }
            }

            if (victoryBannerRoot != null) victoryBannerRoot.SetActive(false);
            if (victoryBannerText != null) victoryBannerText.text = string.Empty;

            _bus.Subscribe<BaseDamagedEvent>(OnBaseDamaged);
            _bus.Subscribe<FactionSkillStateChangedEvent>(OnSkillChanged);
            _bus.Subscribe<UnitChargeChangedEvent>(OnUnitChargeChanged);
            _bus.Subscribe<PlinkoSupplyChangedEvent>(OnSupplyChanged);
            _bus.Subscribe<MatchEndedEvent>(OnMatchEnded);
        }

        public void Unbind()
        {
            if (_bus != null)
            {
                _bus.Unsubscribe<BaseDamagedEvent>(OnBaseDamaged);
                _bus.Unsubscribe<FactionSkillStateChangedEvent>(OnSkillChanged);
                _bus.Unsubscribe<UnitChargeChangedEvent>(OnUnitChargeChanged);
                _bus.Unsubscribe<PlinkoSupplyChangedEvent>(OnSupplyChanged);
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
            string activeTag = isActive ? "  [" + remainingSeconds.ToString("0.0") + "s]" : string.Empty;
            return skillName + "  (" + currentCharge + "/" + requiredCharge + ")\n<size=20><b>+" + Mathf.RoundToInt(stackPercent) + "%</b></size>" + activeTag;
        }

        private static void ApplyFlagshipSprite(Image img, FactionDefinitionSO faction)
        {
            if (img == null || faction == null) return;
            Sprite chosen = faction.flagshipSprite;
            if (chosen == null && faction.roster != null)
            {
                for (int i = faction.roster.Length - 1; i >= 0; i--)
                {
                    if (faction.roster[i] != null && faction.roster[i].iconSprite != null)
                    {
                        chosen = faction.roster[i].iconSprite;
                        break;
                    }
                }
            }

            if (chosen != null)
            {
                img.sprite = chosen;
                img.preserveAspect = true;
                img.color = Color.white;
                img.enabled = true;
            }
            else
            {
                img.sprite = null;
                img.color = faction.themeColor;
                img.enabled = true;
            }
        }

        private static void UpdateSegments(Image[] segments, int current, int required, bool isActive, Color themeColor)
        {
            if (segments == null || segments.Length == 0) return;
            int total = segments.Length;
            int litCount = isActive
                ? total
                : (required > 0 ? Mathf.Clamp(Mathf.FloorToInt((float)current / required * total), 0, total) : 0);

            Color activeGlow = Color.Lerp(themeColor, Color.white, 0.35f);
            for (int i = 0; i < total; i++)
            {
                if (segments[i] == null) continue;
                segments[i].color = i < litCount ? (isActive ? activeGlow : themeColor) : SegmentEmptyColor;
            }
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

        private void OnSupplyChanged(PlinkoSupplyChangedEvent evt)
        {
            TextMeshProUGUI target = evt.Side == FactionSide.Left ? leftSupplyText : rightSupplyText;
            if (target != null)
            {
                target.text = "SUPPLY " + evt.TotalOwnedBalls + "/" + evt.MaxTotalBalls;
            }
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
            if (_setup == null) return;

            FactionDefinitionSO faction = evt.Side == FactionSide.Left ? _setup.leftFaction : _setup.rightFaction;
            if (faction == null || faction.factionSkill == null) return;

            if (target != null)
            {
                target.text = FormatSkillLabel(
                    faction.factionSkill.skillName,
                    evt.CurrentCharge,
                    evt.RequiredCharge,
                    evt.StackPercent,
                    evt.IsActive,
                    evt.RemainingSeconds);
            }

            Image[] segments = evt.Side == FactionSide.Left ? leftSkillSegments : rightSkillSegments;
            Color theme = evt.Side == FactionSide.Left ? _leftThemeColor : _rightThemeColor;
            UpdateSegments(segments, evt.CurrentCharge, evt.RequiredCharge, evt.IsActive, theme);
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
