using TMPro;
using UnityEngine;
using UnityEngine.UI;
using ArknightsPlinko.Core;
using ArknightsPlinko.Data;

namespace ArknightsPlinko.UI
{
    public sealed partial class MatchHudController : MonoBehaviour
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

        [Header("简约高端战术动效绑定（可选）")]
        [SerializeField] private RectTransform leftBaseHpFill;
        [SerializeField] private RectTransform leftBaseHpTrail;
        [SerializeField] private GameObject leftPurgeNotch;
        [SerializeField] private RectTransform rightBaseHpFill;
        [SerializeField] private RectTransform rightBaseHpTrail;
        [SerializeField] private GameObject rightPurgeNotch;
        [SerializeField] private Image liveMapDot;

        private MatchEventBus _bus;
        private MatchSetupSO _setup;
        private Color _leftThemeColor = new Color(0.56f, 0.72f, 0.30f, 1f);
        private Color _rightThemeColor = new Color(0.95f, 0.62f, 0.20f, 1f);

        private float _leftHpRatio = 1f;
        private float _leftHpTrailRatio = 1f;
        private float _leftHpPulse;
        private float _rightHpRatio = 1f;
        private float _rightHpTrailRatio = 1f;
        private float _rightHpPulse;
        private bool _leftSkillActive;
        private bool _rightSkillActive;
        private float _lastLeftSupply;
        private float _lastRightSupply;
        private float _leftSupplyPulse;
        private float _rightSupplyPulse;
        private readonly float[] _leftSlotPulses = new float[4];
        private readonly float[] _rightSlotPulses = new float[4];
        private readonly int[] _lastLeftSlotBalls = new int[4];
        private readonly int[] _lastRightSlotBalls = new int[4];
        private float _victoryPopTimer;

        private static readonly Color SegmentEmptyColor = new Color32(69, 72, 75, 255);
        private static Color HpTint(Color faction) => Color.Lerp(faction, Color.white, .46f);
        private static readonly Color HpLowTextColor = new Color(1.00f, 0.44f, 0.38f, 1f);
        private static readonly Color HpFlashColor = new Color(1.00f, 0.32f, 0.28f, 1f);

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

        public void ConfigureTelemetryReferences(
            RectTransform leftHpFill, RectTransform leftHpTrail, GameObject leftNotch,
            RectTransform rightHpFill, RectTransform rightHpTrail, GameObject rightNotch,
            Image mapLiveIndicator)
        {
            leftBaseHpFill = leftHpFill;
            leftBaseHpTrail = leftHpTrail;
            leftPurgeNotch = leftNotch;
            rightBaseHpFill = rightHpFill;
            rightBaseHpTrail = rightHpTrail;
            rightPurgeNotch = rightNotch;
            liveMapDot = mapLiveIndicator;
        }

        public void Bind(MatchSetupSO setup, MatchEventBus bus)
        {
            Unbind();
            if (setup == null || bus == null) return;

            InstallLayout();
            _setup = setup;
            _bus = bus;

            _leftHpRatio = 1f;
            _leftHpTrailRatio = 1f;
            _rightHpRatio = 1f;
            _rightHpTrailRatio = 1f;
            _leftHpPulse = 0f;
            _rightHpPulse = 0f;
            _leftSkillActive = false;
            _rightSkillActive = false;
            _leftSupplyPulse = 0f;
            _rightSupplyPulse = 0f;
            _victoryPopTimer = 0f;

            for (int i = 0; i < 4; i++)
            {
                _leftSlotPulses[i] = 0f;
                _rightSlotPulses[i] = 0f;
                _lastLeftSlotBalls[i] = 0;
                _lastRightSlotBalls[i] = 0;
            }

            if (setup.leftFaction != null)
            {
                _leftThemeColor = Accent(setup.leftFaction);
                if (leftFactionTitle != null) leftFactionTitle.text = setup.leftFaction.factionName;
                if (leftBaseHpText != null)
                {
                    leftBaseHpText.text = Mathf.RoundToInt(setup.leftFaction.baseMaxHp).ToString();
                    leftBaseHpText.color = HpTint(_leftThemeColor);
                    leftBaseHpText.transform.localScale = Vector3.one;
                }
                if (leftAccentStrip != null) leftAccentStrip.color = _leftThemeColor;
                ApplyFlagshipSprite(leftFlagshipImage, setup.leftFaction, false);
                if (_showcase == null && leftSkillText != null && setup.leftFaction.factionSkill != null)
                {
                    leftSkillText.text = FormatFactionSkill(setup.leftFaction.factionSkill, 0, setup.leftFaction.factionSkill.ballsRequired,
                        setup.leftFaction.factionSkill is SalviaSkillSO salvia ? 100f * salvia.divisionChance : 0f, false, 0f);
                }
                UpdateSegments(leftSkillSegments, 0, 10, false, _leftThemeColor);
                InitializeSlotLabels(leftSlotChargeTexts, setup.leftFaction);
                if (_showcase == null && leftSupplyText != null)
                {
                    _lastLeftSupply = 5;
                    leftSupplyText.text = "FIRE 5s";
                }
                SetUiBarRatio(leftBaseHpFill, 1f, false);
                SetUiBarRatio(leftBaseHpTrail, 1f, false);
                if (leftPurgeNotch != null) leftPurgeNotch.SetActive(true);
            }

            if (setup.rightFaction != null)
            {
                _rightThemeColor = Accent(setup.rightFaction);
                if (rightFactionTitle != null) rightFactionTitle.text = setup.rightFaction.factionName;
                if (rightBaseHpText != null)
                {
                    rightBaseHpText.text = Mathf.RoundToInt(setup.rightFaction.baseMaxHp).ToString();
                    rightBaseHpText.color = HpTint(_rightThemeColor);
                    rightBaseHpText.transform.localScale = Vector3.one;
                }
                if (rightAccentStrip != null) rightAccentStrip.color = _rightThemeColor;
                ApplyFlagshipSprite(rightFlagshipImage, setup.rightFaction, true);
                if (_showcase == null && rightSkillText != null && setup.rightFaction.factionSkill != null)
                {
                    rightSkillText.text = FormatFactionSkill(setup.rightFaction.factionSkill, 0, setup.rightFaction.factionSkill.ballsRequired,
                        setup.rightFaction.factionSkill is SalviaSkillSO salvia ? 100f * salvia.divisionChance : 0f, false, 0f);
                }
                UpdateSegments(rightSkillSegments, 0, 10, false, _rightThemeColor);
                InitializeSlotLabels(rightSlotChargeTexts, setup.rightFaction);
                if (_showcase == null && rightSupplyText != null)
                {
                    _lastRightSupply = 5;
                    rightSupplyText.text = "FIRE 5s";
                }
                SetUiBarRatio(rightBaseHpFill, 1f, true);
                SetUiBarRatio(rightBaseHpTrail, 1f, true);
                if (rightPurgeNotch != null) rightPurgeNotch.SetActive(true);
            }

            if (victoryBannerRoot != null)
            {
                victoryBannerRoot.SetActive(false);
                victoryBannerRoot.transform.localScale = Vector3.one;
            }
            if (victoryBannerText != null) victoryBannerText.text = string.Empty;
            if (_scoreResult != null) _scoreResult.gameObject.SetActive(false);

            if (_showcase != null)
            {
                bool compact = CompactBattle(setup);
                FitPortraitContrast(compact);
                BindCard(setup.leftFaction, false, compact);
                BindCard(setup.rightFaction, true, compact);
                SetClock(0);
                _lastLeftSupply = _lastRightSupply = 5;
                _interval.text = "5 秒 / 球";
            }

            _bus.Subscribe<BaseDamagedEvent>(OnBaseDamaged);
            _bus.Subscribe<BaseEmergencyPurgeEvent>(OnBaseEmergencyPurge);
            _bus.Subscribe<FactionSkillStateChangedEvent>(OnSkillChanged);
            if (_showcase != null) _bus.Subscribe<Battle.EpisodeThreeEvent>(OnDivision);
            _bus.Subscribe<UnitChargeChangedEvent>(OnUnitChargeChanged);
            _bus.Subscribe<ReinforcementChargeChangedEvent>(OnReinforcementChargeChanged);
            _bus.Subscribe<PlinkoSupplyChangedEvent>(OnSupplyChanged);
            _bus.Subscribe<MatchEndedEvent>(OnMatchEnded);
        }

        public void Unbind()
        {
            ReleaseTowerFeeds();
            foreach (var card in _cards) card?.Relics?.Hide();
            if (_bus != null)
            {
                _bus.Unsubscribe<BaseDamagedEvent>(OnBaseDamaged);
                _bus.Unsubscribe<BaseEmergencyPurgeEvent>(OnBaseEmergencyPurge);
                _bus.Unsubscribe<FactionSkillStateChangedEvent>(OnSkillChanged);
                _bus.Unsubscribe<Battle.EpisodeThreeEvent>(OnDivision);
                _bus.Unsubscribe<UnitChargeChangedEvent>(OnUnitChargeChanged);
                _bus.Unsubscribe<ReinforcementChargeChangedEvent>(OnReinforcementChargeChanged);
                _bus.Unsubscribe<PlinkoSupplyChangedEvent>(OnSupplyChanged);
                _bus.Unsubscribe<MatchEndedEvent>(OnMatchEnded);
                _bus = null;
            }
            _setup = null;
        }

        private void OnDestroy()
        {
            Unbind();
            _showcase?.Dispose();
        }

        private void Update()
        {
            // During fixed-frame export, wall time can be much shorter than a video frame.
            float dt = CompactBattle(_setup) && Time.captureDeltaTime > 0f
                ? Time.captureDeltaTime : Time.unscaledDeltaTime;
            if (_setup != null && _showcase != null && Time.timeScale > 0f)
            {
                TickDivision(_cards[0], dt);
                TickDivision(_cards[1], dt);
            }

            // Smooth Base HP trail drain + hit pop animation
            TickHpAnimation(ref _leftHpPulse, _leftHpRatio, ref _leftHpTrailRatio, leftBaseHpText, leftBaseHpTrail, false, dt);
            TickHpAnimation(ref _rightHpPulse, _rightHpRatio, ref _rightHpTrailRatio, rightBaseHpText, rightBaseHpTrail, true, dt);

            // Supply pill growth pulse
            TickSupplyPulse(ref _leftSupplyPulse, leftSupplyText, dt);
            TickSupplyPulse(ref _rightSupplyPulse, rightSupplyText, dt);

            // Lower slot charge pill pop animation
            for (int i = 0; i < 4; i++)
            {
                TickSlotPulse(ref _leftSlotPulses[i], leftSlotChargeTexts != null && i < leftSlotChargeTexts.Length ? leftSlotChargeTexts[i] : null, dt);
                TickSlotPulse(ref _rightSlotPulses[i], rightSlotChargeTexts != null && i < rightSlotChargeTexts.Length ? rightSlotChargeTexts[i] : null, dt);
            }

            // Gentle active-skill shimmer on accent strips
            float breath = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 5.2f);
            if (leftAccentStrip != null)
            {
                leftAccentStrip.color = _leftSkillActive
                    ? Color.Lerp(_leftThemeColor, Color.white, 0.22f + breath * 0.26f)
                    : _leftThemeColor;
            }
            if (rightAccentStrip != null)
            {
                rightAccentStrip.color = _rightSkillActive
                    ? Color.Lerp(_rightThemeColor, Color.white, 0.22f + breath * 0.26f)
                    : _rightThemeColor;
            }

            // Live tactical map green status pulse
            if (liveMapDot != null)
            {
                float dotA = 0.45f + 0.55f * (0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 3.4f));
                liveMapDot.color = new Color(0.24f, 0.90f, 0.54f, dotA);
            }

            // Let the last damage numbers clear the middle before showing the result.
            if (_scoreResult != null && _scoreResult.isActiveAndEnabled && _scoreResult.alpha < 1f)
            {
                _scoreResultAge += Time.deltaTime;
                _scoreResult.alpha = Mathf.SmoothStep(0, 1, (_scoreResultAge - .6f) / .22f);
            }
            // Crisp victory banner entrance
            if (_victoryPopTimer > 0f && victoryBannerRoot != null)
            {
                _victoryPopTimer = Mathf.Max(0f, _victoryPopTimer - dt);
                float u = 1f - (_victoryPopTimer / 0.28f);
                float ease = 1f - (1f - u) * (1f - u) * (1f - u);
                victoryBannerRoot.transform.localScale = new Vector3(1f, Mathf.Lerp(0.15f, 1f, ease), 1f);
            }
        }

        public static string FormatSlotChargeLabel(int currentBalls, int costBalls, bool isLocked, float unlockProgress)
        {
            return isLocked
                ? "LOCK " + Mathf.RoundToInt(Mathf.Clamp01(unlockProgress) * 100f) + "%"
                : currentBalls + "/" + costBalls;
        }

        private static string FormatFactionSkill(FactionSkillSO skill, int charge, int required, float stack, bool active, float seconds)
        {
            if (skill.kind == FactionSkillKind.RelicAmplification)
            {
                int level = RelicLevel(stack);
                return RelicTitle(skill, level) + (level == InvitationSkillSO.MaxRelicLevel ? "  MAX" : $"  {charge}/{required}");
            }
            if (skill.kind == FactionSkillKind.Division)
                return $"{skill.skillName}  {stack:0.##}%  {charge}/{required}";
            if (skill.kind == FactionSkillKind.StatBuff)
                return FormatSkillLabel(skill.skillName, charge, required, stack, active, seconds);
            string effect = skill.kind == FactionSkillKind.BloodDebt ? (active ? "清算时刻" : "召唤家族灭迹人") :
                skill.kind == FactionSkillKind.BurningReeds ? (active ? "芦苇燃烧中" : "点燃交战区域") :
                skill.kind == FactionSkillKind.Stealth
                ? (active ? "隐匿中" : "接近敌人时显形")
                : (active ? "攻速 +100%" : "击落无人机提升攻速");
            string timer = active ? $"  {seconds:0.0}s" : "";
            return $"{skill.skillName}  ({charge}/{required})\n<size=20><b>{effect}{timer}</b></size>";
        }

        public static string FormatSkillLabel(string skillName, int currentCharge, int requiredCharge, float stackPercent, bool isActive, float remainingSeconds)
        {
            string activeTag = isActive ? "  [" + remainingSeconds.ToString("0.0") + "s]" : string.Empty;
            return skillName + "  (" + currentCharge + "/" + requiredCharge + ")\n<size=20><b>+" + Mathf.RoundToInt(stackPercent) + "%</b></size>" + activeTag;
        }

        private void TickHpAnimation(
            ref float pulse, float hpRatio, ref float trailRatio,
            TextMeshProUGUI text, RectTransform trailRt, bool rightAnchored, float dt)
        {
            if (trailRatio > hpRatio)
            {
                trailRatio = Mathf.MoveTowards(trailRatio, hpRatio, dt * 0.45f);
                SetUiBarRatio(trailRt, trailRatio, rightAnchored);
            }

            Color baseCol = hpRatio <= 0.22f ? HpLowTextColor : HpTint(rightAnchored ? _rightThemeColor : _leftThemeColor);
            if (pulse > 0f && text != null)
            {
                pulse = Mathf.Max(0f, pulse - dt * 4.5f);
                float p = Mathf.Sin(pulse * Mathf.PI);
                text.transform.localScale = Vector3.one * (1f + 0.05f * p);
                text.color = Color.Lerp(baseCol, HpFlashColor, pulse);
            }
            else if (text != null)
            {
                text.transform.localScale = Vector3.one;
                text.color = baseCol;
            }
        }

        private static void TickSupplyPulse(ref float pulse, TextMeshProUGUI label, float dt)
        {
            if (pulse <= 0f || label == null) return;
            pulse = Mathf.Max(0f, pulse - dt * 3.8f);
            Transform target = label.transform.parent != null ? label.transform.parent : label.transform;
            float p = Mathf.Sin(pulse * Mathf.PI);
            target.localScale = Vector3.one * (1f + 0.16f * p);
            label.color = Color.Lerp(Color.white, new Color(1f, 0.88f, 0.36f, 1f), pulse);
        }

        private static void TickSlotPulse(ref float pulse, TextMeshProUGUI label, float dt)
        {
            if (pulse <= 0f || label == null) return;
            pulse = Mathf.Max(0f, pulse - dt * 5.0f);
            float p = Mathf.Sin(pulse * Mathf.PI);
            label.transform.localScale = Vector3.one * (1f + 0.20f * p);
            label.color = Color.Lerp(Color.white, new Color(1f, 0.90f, 0.44f, 1f), pulse);
        }

        private static void SetUiBarRatio(RectTransform rt, float ratio, bool rightAnchored)
        {
            if (rt == null) return;
            float r = Mathf.Clamp01(ratio);
            if (rightAnchored)
            {
                rt.anchorMin = new Vector2(1f - r, rt.anchorMin.y);
                rt.anchorMax = new Vector2(1f, rt.anchorMax.y);
            }
            else
            {
                rt.anchorMin = new Vector2(0f, rt.anchorMin.y);
                rt.anchorMax = new Vector2(r, rt.anchorMax.y);
            }
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        private static void ApplyFlagshipSprite(Image img, FactionDefinitionSO faction, bool mirrorHorizontal)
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

            // Mirror right faction flagship horizontally so Left and Right portraits face each other symmetrically!
            img.transform.localScale = new Vector3(mirrorHorizontal ? -1f : 1f, 1f, 1f);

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

        private static void UpdateSegments(Image[] segments, int current, int required, bool isActive, Color themeColor, bool division = false)
        {
            if (segments == null || segments.Length == 0) return;
            int total = division ? Mathf.Clamp(required, 1, segments.Length) : segments.Length;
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
                // The board publishes the actual lock state on reset.
                labels[i].transform.localScale = Vector3.one;
                labels[i].text = "0/" + unit.plinkoBallCost;
                bool startsLocked = i > 0;
                labels[i].color = startsLocked ? new Color(0.55f, 0.62f, 0.70f, 0.85f) : Color.white;
            }
        }

        private void OnReinforcementChargeChanged(ReinforcementChargeChangedEvent evt)
        {
            if (_showcase == null) return;
            bool right = evt.Side == FactionSide.Right;
            ResizeSlotBar(_cards[right ? 1 : 0].SlotProgress[0], right,
                Mathf.Clamp01((float)evt.CurrentBalls / Mathf.Max(1, evt.RequiredBalls)));
        }

        private void OnUnitChargeChanged(UnitChargeChangedEvent evt)
        {
            bool isLeft = evt.Side == FactionSide.Left;
            TextMeshProUGUI[] arr = isLeft ? leftSlotChargeTexts : rightSlotChargeTexts;
            if (arr == null || evt.SlotIndex < 0 || evt.SlotIndex >= arr.Length || arr[evt.SlotIndex] == null) return;
            if (_showcase != null)
            {
                var badge = arr[evt.SlotIndex].transform.parent.gameObject;
                if (badge.activeSelf == evt.IsLocked) badge.SetActive(!evt.IsLocked);
                if (evt.IsLocked) return;
                // The T1 badge shows its direct cost, while the line tracks reinforcements.
                if (evt.SlotIndex != 0)
                    ResizeSlotBar(_cards[isLeft ? 0 : 1].SlotProgress[evt.SlotIndex], !isLeft,
                        Mathf.Clamp01((float)evt.CurrentBalls / Mathf.Max(1, evt.CostBalls)));
            }
            arr[evt.SlotIndex].text = evt.SlotIndex == 3 && evt.CurrentBalls >= evt.CostBalls && evt.CostBalls > 0
                ? "待命" : evt.CurrentBalls + " / " + evt.CostBalls;

            int[] prevArr = isLeft ? _lastLeftSlotBalls : _lastRightSlotBalls;
            float[] pulseArr = isLeft ? _leftSlotPulses : _rightSlotPulses;
            if (!evt.IsLocked && evt.CurrentBalls != prevArr[evt.SlotIndex])
            {
                pulseArr[evt.SlotIndex] = 1f;
                prevArr[evt.SlotIndex] = evt.CurrentBalls;
            }
            else if (evt.IsLocked)
            {
                arr[evt.SlotIndex].color = new Color(0.55f, 0.62f, 0.70f, 0.85f);
            }
            else if (pulseArr[evt.SlotIndex] <= 0f)
            {
                arr[evt.SlotIndex].color = Color.white;
            }
        }

        private void OnSupplyChanged(PlinkoSupplyChangedEvent evt)
        {
            bool isLeft = evt.Side == FactionSide.Left;
            TextMeshProUGUI target = isLeft ? leftSupplyText : rightSupplyText;
            float intervalSec = Mathf.Max(1f, evt.UpperFireIntervalSeconds);
            if (_interval != null && isLeft && intervalSec != _lastLeftSupply)
                _interval.text = intervalSec.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) + " 秒 / 球";
            if (_interval == null && target != null)
            {
                target.text = "FIRE " + intervalSec + "s";
            }

            if (isLeft)
            {
                if (intervalSec < _lastLeftSupply) _leftSupplyPulse = 1f;
                _lastLeftSupply = intervalSec;
            }
            else
            {
                if (intervalSec < _lastRightSupply) _rightSupplyPulse = 1f;
                _lastRightSupply = intervalSec;
            }
        }

        private static bool CompactBattle(MatchSetupSO setup)
        {
            bool Third(FactionDefinitionSO faction) =>
                faction?.factionSkill is InvitationSkillSO || faction?.factionSkill is SalviaSkillSO;
            return setup != null && (setup.episodeNumber == 2 || setup.episodeNumber == 3 ||
                                     Third(setup.leftFaction) || Third(setup.rightFaction));
        }

        internal void RefreshTowers(Battle.BattleSimulation sim)
        {
            RefreshTower(sim.LeftBase, leftBaseHpText, leftPurgeNotch, false);
            RefreshTower(sim.RightBase, rightBaseHpText, rightPurgeNotch, true);
        }

        private void RefreshTower(Battle.BaseTowerState tower, TMP_Text score, GameObject notch, bool right)
        {
            if (score != null) score.text = Mathf.CeilToInt(tower.CurrentHp).ToString();
            if (notch == null) return;
            float threshold = tower.EmergencyPurgeThreshold / tower.MaxHp;
            notch.SetActive(!tower.HasTriggeredEmergencyPurge && threshold > 0f && threshold < 1f);
            Place(notch.transform, Mathf.Clamp(threshold - .005f, 0, .99f), -.5f, .01f, 2, right);
        }

        private void OnBaseDamaged(BaseDamagedEvent evt)
        {
            if (evt.HitKind == HitEffectKind.RelicImpact)
                _towerFeeds[(int)evt.Side]?.Impact(evt.DamageDealt);
            bool isLeft = evt.Side == FactionSide.Left;
            TextMeshProUGUI target = isLeft ? leftBaseHpText : rightBaseHpText;
            if (target != null)
            {
                target.text = Mathf.CeilToInt(Mathf.Max(0f, evt.CurrentHp)).ToString();
            }

            float ratio = evt.MaxHp > 0f ? Mathf.Clamp01(evt.CurrentHp / evt.MaxHp) : 0f;
            if (isLeft)
            {
                _leftHpRatio = ratio;
                _leftHpPulse = 1f;
                SetUiBarRatio(leftBaseHpFill, ratio, false);
            }
            else
            {
                _rightHpRatio = ratio;
                _rightHpPulse = 1f;
                SetUiBarRatio(rightBaseHpFill, ratio, true);
            }
        }

        private void OnBaseEmergencyPurge(BaseEmergencyPurgeEvent evt)
        {
            // Strictly no text banner on purge — only extinguish the spent 500-HP threshold notch on the card's HP bar
            if (evt.DefendingSide == FactionSide.Left && leftPurgeNotch != null) leftPurgeNotch.SetActive(false);
            if (evt.DefendingSide == FactionSide.Right && rightPurgeNotch != null) rightPurgeNotch.SetActive(false);
        }

        private void OnSkillChanged(FactionSkillStateChangedEvent evt)
        {
            bool isLeft = evt.Side == FactionSide.Left;
            if (isLeft) _leftSkillActive = evt.IsActive;
            else _rightSkillActive = evt.IsActive;

            TextMeshProUGUI target = isLeft ? leftSkillText : rightSkillText;
            if (_setup == null) return;

            FactionDefinitionSO faction = isLeft ? _setup.leftFaction : _setup.rightFaction;
            if (faction == null || faction.factionSkill == null) return;

            if (_showcase != null)
                ShowSkill(!isLeft, evt, faction.factionSkill);
            else if (target != null)
            {
                target.text = FormatFactionSkill(
                    faction.factionSkill,
                    evt.CurrentCharge,
                    evt.RequiredCharge,
                    evt.StackPercent,
                    evt.IsActive,
                    evt.RemainingSeconds);
            }

            Image[] segments = isLeft ? leftSkillSegments : rightSkillSegments;
            Color theme = isLeft ? _leftThemeColor : _rightThemeColor;
            UpdateSegments(segments, evt.CurrentCharge, evt.RequiredCharge, _showcase == null && evt.IsActive, theme,
                _showcase != null && faction.factionSkill is SalviaSkillSO);
        }

        private void OnMatchEnded(MatchEndedEvent evt)
        {
            if (_showcase != null && CompactBattle(_setup))
            {
                ShowScoreResult(evt.Winner == FactionSide.Left ? _setup.leftFaction : _setup.rightFaction);
                return;
            }
            if (victoryBannerRoot != null)
            {
                victoryBannerRoot.SetActive(true);
                victoryBannerRoot.transform.localScale = new Vector3(1f, 0.15f, 1f);
                _victoryPopTimer = 0.28f;
            }
            if (victoryBannerText != null && _setup != null)
            {
                FactionDefinitionSO winnerFaction = evt.Winner == FactionSide.Left ? _setup.leftFaction : _setup.rightFaction;
                string winnerName = winnerFaction != null ? winnerFaction.factionName : evt.Winner.ToString();
                victoryBannerText.text = winnerName + "  //  VICTORY";
            }
        }
    }
}
