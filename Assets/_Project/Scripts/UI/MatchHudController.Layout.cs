using ArknightsPlinko.Data;
using ArknightsPlinko.Core;
using ArknightsPlinko.Plinko;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ArknightsPlinko.UI
{
    // The saved arena and regenerated scenes share the same serialized HUD references.
    // Bind applies the spectator layout once and keeps the existing event subscriptions.
    public sealed partial class MatchHudController
    {
        private BossShowcase _showcase;
        private Image _portraitBacklight;
        private RawImage _portraitShade;
        private TextMeshProUGUI _clock, _interval;
        private CanvasGroup _scoreResult;
        private float _scoreResultAge;
        private TextMeshProUGUI _winner;
        private int _shownSecond = -1;
        private readonly ScoreCard[] _cards = new ScoreCard[2];

        private sealed class ScoreCard
        {
            public RelicMeter Relics;
            public int DivisionCount;
            public string DivisionLabel;
            public float DivisionTimer;
            public bool DivisionPending;
            public TextMeshProUGUI Name, Code, Charge, Effect, Countdown;
            public Image Fill, Accent, Banner, Duration;
            public readonly RectTransform[] SlotProgress = new RectTransform[4];
            public bool InlineEffect;
            public int Tenths = -1;
            public int Balls = -1;
        }

        private static readonly Color Ink = new Color32(24, 27, 30, 250);
        internal static Color Accent(FactionDefinitionSO faction)
        {
            switch (faction.factionId)
            {
                case "reunion_main": return new Color32(255, 112, 77, 255);
                case "kazimierz_knights": return new Color32(243, 190, 82, 255);
                default: return faction.themeColor;
            }
        }

        // Coordinates are fractions from the top left. Mirroring preserves upright type.
        private static void Place(Transform child, float x, float y, float w, float h, bool mirror = false)
        {
            var r = (RectTransform)child;
            if (mirror) x = 1 - x - w;
            r.anchorMin = new Vector2(x, 1 - y - h);
            r.anchorMax = new Vector2(x + w, 1 - y);
            r.offsetMin = r.offsetMax = Vector2.zero;
        }

        private static T Graphic<T>(Transform parent, string name) where T : Graphic
        {
            var obj = new GameObject(name, typeof(RectTransform));
            obj.layer = parent.gameObject.layer;
            obj.transform.SetParent(parent, false);
            var graphic = obj.AddComponent<T>();
            graphic.raycastTarget = false;
            Place(obj.transform, 0, 0, 1, 1);
            return graphic;
        }

        private static void Style(TextMeshProUGUI label, float size, TextAlignmentOptions align, bool bold = false)
        {
            label.fontSize = size;
            label.fontStyle = bold ? FontStyles.Bold : FontStyles.Normal;
            label.enableWordWrapping = false;
            label.enableAutoSizing = false;
            label.alignment = align;
            label.color = Color.white;
        }

        private static TextMeshProUGUI Label(Transform parent, string name, float size,
            TextAlignmentOptions align = TextAlignmentOptions.Center, bool bold = false)
        {
            var text = Graphic<TextMeshProUGUI>(parent, name);
            Style(text, size, align, bold);
            return text;
        }

        private static Transform Frame(Transform frame)
        {
            frame.GetComponent<Image>().enabled = false;
            var inner = frame.Find("InnerFill");
            inner.GetComponent<Image>().enabled = false;
            Place(inner, 0, 0, 1, 1);
            return inner;
        }

        private void InstallLayout()
        {
            if (_showcase != null || !Application.isPlaying || transform.Find("CenterVsPanel/InnerFill") == null) return;
            // PlinkoHudAnchorSync fits both frames to the projected gap between the rigs.
            var center = Frame(transform.Find("CenterVsPanel"));
            var backdrop = center.GetComponent<Image>();
            backdrop.enabled = true;
            backdrop.sprite = Resources.Load<Sprite>("Broadcast/Showcase");
            backdrop.color = Color.white;
            center.Find("VsHexBadge").gameObject.SetActive(false);
            var output = Graphic<RawImage>(center, "LiveBossPortraits");
            output.transform.SetAsFirstSibling();
            _showcase = new BossShowcase(output);
            var shade = Graphic<Image>(center, "PortraitFade");
            shade.sprite = Resources.Load<Sprite>("Broadcast/Veil");
            var vs = Label(center, "Versus", 22, TextAlignmentOptions.Center, true);
            vs.text = "V S";
            vs.color = new Color32(183, 190, 193, 255);
            Place(vs.transform, .41f, .223f, .18f, .13f);
            _clock = Label(center, "MatchTime", 39);
            Place(_clock.transform, .376f, .34f, .248f, .205f);
            _interval = Label(center, "FireInterval", 16);
            _interval.color = new Color32(202, 208, 210, 255);
            Place(_interval.transform, .39f, .54f, .22f, .15f);
            leftSupplyText.transform.parent.gameObject.SetActive(false);
            rightSupplyText.transform.parent.gameObject.SetActive(false);
            InstallMap();
            _cards[0] = InstallCard(center, false);
            _cards[1] = InstallCard(center, true);
        }

        internal void FitShowcase(float aspect)
        {
            _showcase?.Fit(aspect);
        }

        private void InstallMap()
        {
            var panel = Frame(transform.Find("TacticalMapOuter"));
            panel.Find("LiveDot").gameObject.SetActive(false);
            panel.Find("MapHeader").gameObject.SetActive(false);
            var map = panel.Find("TacticalMap");
            Place(map, 0, 0, 1, 1);
            var frame = map.Find("ViewportFrame");
            frame.GetComponent<Image>().color = new Color(1, 1, 1, .065f);
            foreach (Transform line in frame) line.gameObject.SetActive(false);
            for (int i = 0; i < 2; i++)
            {
                var edge = Graphic<Image>(frame, "ViewEdge");
                edge.color = new Color(1, 1, 1, .78f);
                Place(edge.transform, 0, 0, .005f, 1, i == 1);
                for (int k = 0; k < 2; k++)
                    Place(Graphic<Image>(frame, "Corner").transform, 0, k * .976f, .044f, .024f, i == 1);
                var dim = Graphic<Image>(frame, "OutsideView");
                dim.color = new Color(0, .02f, .05f, .25f);
                Place(dim.transform, -4, 0, 4, 1, i == 1);
            }
            map.gameObject.AddComponent<RectMask2D>();
        }

        private ScoreCard InstallCard(Transform center, bool right)
        {
            string side = right ? "Right" : "Left";
            var align = right ? TextAlignmentOptions.Right : TextAlignmentOptions.Left;
            var opposite = right ? TextAlignmentOptions.Left : TextAlignmentOptions.Right;
            var card = new ScoreCard();
            var title = right ? rightFactionTitle : leftFactionTitle;
            card.Code = center.Find(side + "SubTag").GetComponent<TextMeshProUGUI>();
            Style(card.Code, 13, align, true);
            card.Code.characterSpacing = 16;
            Place(card.Code.transform, .04f, .71f, .36f, .09f, right);
            Style(title, 27, align, true);
            Place(title.transform, .04f, .797f, .43f, .17f, right);
            card.Accent = right ? rightAccentStrip : leftAccentStrip;
            card.Accent.transform.SetParent(center, false);
            Place(card.Accent.transform, 0, .747f, .007f, .194f, right);
            card.Code.transform.SetAsLastSibling();
            title.transform.SetAsLastSibling();

            var slots = right ? rightSlotChargeTexts : leftSlotChargeTexts;
            for (int i = 0; i < slots.Length; i++)
            {
                var bar = Graphic<Image>(slots[i].transform.parent, "SlotProgress");
                bar.rectTransform.pivot = new Vector2(right ? 1 : 0, .5f);
                card.SlotProgress[i] = bar.rectTransform;
            }

            var cardFrame = transform.Find(side + "HudCard");
            Place(cardFrame, .0125f, PlinkoLayout.BoardHeight, .2875f, .0824f, right);
            var body = Frame(cardFrame);
            var background = Graphic<Image>(body, "ScorePlate");
            background.transform.SetAsFirstSibling();
            background.sprite = Resources.Load<Sprite>("Broadcast/Plate");
            background.color = Ink;
            if (right) background.rectTransform.localScale = new Vector3(-1, 1, 1);

            var hp = right ? rightBaseHpText : leftBaseHpText;
            Style(hp, 61, TextAlignmentOptions.Center);
            hp.font = BattleNumerals.Score;
            hp.characterSpacing = 2f;
            hp.enableAutoSizing = true;
            hp.fontSizeMin = 24;
            hp.fontSizeMax = 61;
            Place(hp.transform, 0, .02f, .365f, .86f, right);
            Place(body.Find("HpDivider"), .371f, .15f, .002f, .65f, right);
            var well = body.Find("CardHpWell");
            well.GetComponent<Image>().color = new Color32(66, 72, 74, 255);
            Place(well, 0, .90f, .355f, .057f, right);
            card.Fill = well.Find("CardHpFill").GetComponent<Image>();
            var notch = well.Find("CardPurgeNotch");
            notch.GetComponent<Image>().color = Color.white;
            Place(notch, .195f, -.5f, .01f, 2, right);

            card.Name = right ? rightSkillText : leftSkillText;
            Style(card.Name, 21, align, true);
            Place(card.Name.transform, .412f, .09f, .34f, .39f, right);
            card.Charge = Label(body, "SkillCharge", 22, opposite, true);
            Place(card.Charge.transform, .745f, .09f, .17f, .39f, right);
            var segments = right ? rightSkillSegments : leftSkillSegments;
            Place(segments[0].transform.parent, .412f, .607f, .505f, .09f, right);

            card.Banner = Graphic<Image>(body, "ActiveSkill");
            card.Banner.sprite = background.sprite;
            if (right) card.Banner.rectTransform.localScale = new Vector3(-1, 1, 1);
            var content = new GameObject("Status", typeof(RectTransform)).transform;
            content.SetParent(card.Banner.transform, false);
            Place(content, 0, 0, 1, 1);
            if (right) content.localScale = new Vector3(-1, 1, 1);
            card.Effect = Label(content, "Effect", 21, opposite, true);
            card.Countdown = Label(content, "TimeLeft", 22, align, true);
            card.Effect.color = card.Countdown.color = Ink;
            card.Duration = Graphic<Image>(content, "Duration");
            return card;
        }

        private static void PlaceEffect(ScoreCard card, bool right, bool inline)
        {
            // Fit the active effect over its own label. Leave the next charge, tower
            // health and the space above actors' heads free on both sides.
            card.InlineEffect = inline;
            card.Name.gameObject.SetActive(true);
            var near = right ? TextAlignmentOptions.Right : TextAlignmentOptions.Left;
            var far = right ? TextAlignmentOptions.Left : TextAlignmentOptions.Right;
            card.Effect.alignment = inline ? near : far;
            card.Countdown.alignment = inline ? far : near;
            card.Effect.enableAutoSizing = card.Countdown.enableAutoSizing = inline;
            card.Effect.fontSize = inline ? 19 : 21;
            card.Countdown.fontSize = inline ? 19 : 22;
            if (inline)
            {
                card.Effect.fontSizeMin = card.Countdown.fontSizeMin = 12;
                card.Effect.fontSizeMax = card.Countdown.fontSizeMax = 19;
                Place(card.Banner.transform, .4f, .067f, .346f, .432f, right);
                Place(card.Effect.transform, .035f, 0, .626f, .94f, right);
                Place(card.Countdown.transform, .671f, 0, .27f, .94f, right);
            }
            else
            {
                Place(card.Banner.transform, 0, 1, .968f, .49f, right);
                Place(card.Effect.transform, .30f, 0, .64f, .95f, right);
                Place(card.Countdown.transform, .055f, 0, .24f, .95f, right);
            }
        }

        // The center of the score row is deliberately empty during play.
        // Use it at the end so the native death animations stay in view.
        private void ShowScoreResult(FactionDefinitionSO faction)
        {
            if (_scoreResult == null)
            {
                _scoreResult = new GameObject("ScoreResult", typeof(RectTransform), typeof(CanvasGroup)).GetComponent<CanvasGroup>();
                var root = _scoreResult.transform;
                root.SetParent(transform, false);
                Place(root, .3125f, PlinkoLayout.BoardHeight, .375f, .0824f);
                var plate = Resources.Load<Sprite>("Broadcast/Plate");
                for (int i = 0; i < 2; i++)
                {
                    var half = Graphic<Image>(root, "Plate");
                    half.sprite = plate;
                    half.color = new Color(Ink.r, Ink.g, Ink.b);
                    Place(half.transform, .492f * i, 0, .508f, 1);
                    half.transform.localScale = new Vector3(i == 0 ? -1 : 1, -1, 1);
                }
                _winner = Label(root, "Winner", 38, TextAlignmentOptions.Center, true);
                Place(_winner.transform, .07f, .02f, .86f, .94f);
                _winner.enableAutoSizing = true;
                _winner.fontSizeMin = 18;
                _winner.fontSizeMax = 38;
            }
            var color = ColorUtility.ToHtmlStringRGB(Accent(faction));
            _winner.text = $"{faction.factionName}   <size=75%><color=#{color}><cspace=4>VICTORY</cspace></color></size>";
            _scoreResultAge = _scoreResult.alpha = 0;
            _scoreResult.gameObject.SetActive(true);
        }

        private void FitPortraitContrast(bool ep02)
        {
            if (ep02 && _portraitBacklight == null)
            {
                // Keep the native idle materials and light only the dot pattern behind them.
                var center = _cards[0].Code.transform.parent;
                _portraitBacklight = Graphic<Image>(center, "PortraitBacklight");
                _portraitBacklight.color = new Color32(197, 211, 220, 53);
                _portraitBacklight.transform.SetAsFirstSibling();

                var fade = center.Find("PortraitFade").GetComponent<Image>();
                if (fade.sprite != null)
                {
                    // Only use the plain outer gradient of Veil; the VS panel in its center
                    // would double the sloping border and darken the wolf's eyes.
                    _portraitShade = Graphic<RawImage>(center, "NameFade");
                    _portraitShade.texture = fade.sprite.texture;
                    _portraitShade.uvRect = new Rect(.10f, 0f, .12f, 1f);
                    Place(_portraitShade.transform, 0f, .31f, 1f, .69f);
                    _portraitShade.transform.SetSiblingIndex(fade.transform.GetSiblingIndex() + 1);
                }
            }
            if (_portraitBacklight != null) _portraitBacklight.gameObject.SetActive(ep02);
            if (_portraitShade != null) _portraitShade.gameObject.SetActive(ep02);
        }

        private void BindCard(FactionDefinitionSO faction, bool right, bool inline)
        {
            if (_showcase == null || faction == null) return;
            var card = _cards[right ? 1 : 0];
            var title = right ? rightFactionTitle : leftFactionTitle;
            if (faction.factionId == "reunion_main") title.text = "整合运动";
            card.Code.text = (faction.factionId ?? "").Split('_')[0].ToUpperInvariant();
            if (faction.factionId == "invitation_to_wine") card.Code.text = "INVITATION TO WINE";
            if (faction.factionId == "path_of_life") card.Code.text = "PATH OF LIFE";
            card.Charge.color = card.Banner.color = card.Fill.color = Accent(faction);
            card.Code.fontSize = inline ? 14f : 13f;
            card.Code.color = inline ? Color.Lerp(Accent(faction), Color.white, .33f) : Accent(faction);
            foreach (var progress in card.SlotProgress)
            {
                progress.GetComponent<Image>().color = Accent(faction);
                ResizeSlotBar(progress, right, 0);
            }
            var fallback = right ? rightFlagshipImage : leftFlagshipImage;
            fallback.transform.parent.parent.gameObject.SetActive(!_showcase.Show(faction, right));
            card.Banner.gameObject.SetActive(false);
            PlaceEffect(card, right, inline);
            card.Tenths = card.Balls = -1;
            card.DivisionTimer = 0f;
            card.DivisionCount = 0;
            card.DivisionPending = false;
            var skill = faction.factionSkill;
            bool passive = skill != null && skill.kind == FactionSkillKind.RelicAmplification;
            var segments = right ? rightSkillSegments : leftSkillSegments;
            segments[0].transform.parent.gameObject.SetActive(!passive);
            bool division = skill is SalviaSkillSO;
            FitSegments(segments, right, division ? skill.ballsRequired : segments.Length);
            card.Name.enableAutoSizing = passive || division;
            card.Name.fontSizeMin = 12;
            card.Name.fontSizeMax = card.Name.fontSize = 21;
            card.Charge.enableAutoSizing = passive || division;
            card.Charge.fontSizeMin = 12;
            card.Charge.fontSizeMax = card.Charge.fontSize = 22;
            if (passive)
            {
                if (card.Relics == null) card.Relics = new RelicMeter(card.Name.transform.parent, right);
                card.Relics.Bind(faction);
            }
            if (skill != null)
            {
                if (skill is SalviaSkillSO salvia) ShowDivision(card, skill, salvia.divisionChance * 100f);
                else card.Name.text = passive ? RelicTitle(skill, 0) : skill.skillName;
                card.Charge.text = "0 / " + skill.ballsRequired;
                card.Effect.text = skill.kind == FactionSkillKind.Sponsorship ? $"全军攻速  +{Mathf.RoundToInt((skill.sponsorAttackSpeed - 1f) * 100f)}%" :
                    skill.kind == FactionSkillKind.BloodDebt ? "清算时刻" :
                    skill.kind == FactionSkillKind.Stealth ? "全体隐匿中" : skill.skillName;
            }
        }

        private static void ResizeSlotBar(RectTransform bar, bool right, float fraction)
        {
            bar.anchorMin = bar.anchorMax = new Vector2(.5f, 0);
            bar.sizeDelta = new Vector2(144 * fraction, 3);
            bar.anchoredPosition = new Vector2(right ? 72 : -72, -1);
        }

        private static void FitSegments(Image[] segments, bool right, int cost)
        {
            int count = Mathf.Clamp(cost, 1, segments.Length);
            for (int i = 0; i < segments.Length; i++)
            {
                segments[i].gameObject.SetActive(i < count);
                if (i < count) Place(segments[i].transform, (float)i / count, 0, .86f / count, 1, right);
            }
        }

        private void ShowSkill(bool right, FactionSkillStateChangedEvent state, FactionSkillSO skill)
        {
            var card = _cards[right ? 1 : 0];
            if (skill.kind == FactionSkillKind.RelicAmplification)
            {
                int level = RelicLevel(state.StackPercent);
                card.Name.text = RelicTitle(skill, level);
                card.Relics?.Set(level, state.CurrentCharge, state.RequiredCharge);
                card.Charge.text = level == InvitationSkillSO.MaxRelicLevel ? "MAX" : state.CurrentCharge + " / " + state.RequiredCharge;
                return;
            }
            if (skill is SalviaSkillSO)
            {
                FitSegments(right ? rightSkillSegments : leftSkillSegments, right, state.RequiredCharge);
                ShowDivision(card, skill, state.StackPercent);
            }
            if (state.CurrentCharge != card.Balls || skill is SalviaSkillSO)
            {
                card.Balls = state.CurrentCharge;
                card.Charge.text = state.CurrentCharge + " / " + state.RequiredCharge;
            }
            if (card.Banner.gameObject.activeSelf != state.IsActive)
            {
                card.Banner.gameObject.SetActive(state.IsActive);
                if (card.InlineEffect) card.Name.gameObject.SetActive(!state.IsActive);
            }
            if (!state.IsActive) { card.Tenths = -1; return; }
            int tenths = Mathf.CeilToInt(state.RemainingSeconds * 10);
            if (tenths == card.Tenths) return;
            card.Tenths = tenths;
            card.Countdown.text = (tenths / 10f).ToString("0.0") + (card.InlineEffect ? "s" : " s");
            float fraction = Mathf.Clamp01(state.RemainingSeconds / Mathf.Max(.01f, skill.baseDurationSeconds));
            Place(card.Duration.transform, .034f, .93f, fraction * .966f, .07f, !right);
        }

        internal void SetClock(int seconds)
        {
            if (_clock == null || seconds == _shownSecond) return;
            _shownSecond = seconds;
            _clock.text = $"{seconds / 60:00}:{seconds % 60:00}";
        }
    }
}
