using ArknightsPlinko.Battle;
using ArknightsPlinko.Core;
using ArknightsPlinko.Data;
using ArknightsPlinko.Plinko;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ArknightsPlinko.UI
{
    public sealed partial class MatchHudController
    {
        // Show the number of successful copies for this pulse, including zero.
        // The regular charge readout remains live while the result is visible.
        private void OnDivision(EpisodeThreeEvent e)
        {
            if (e.Cue != EpisodeThreeCue.DivisionPulse && e.Cue != EpisodeThreeCue.Division) return;
            var card = _cards[(int)e.Side];
            if (e.Cue == EpisodeThreeCue.DivisionPulse)
            {
                card.DivisionCount = 0;
                card.DivisionPending = true;
            }
            else ++card.DivisionCount;
        }

        private static void ShowDivision(ScoreCard card, FactionSkillSO skill, float nextPercent)
        {
            card.DivisionLabel = $"{skill.skillName}  {nextPercent:0.##}%";
            RefreshDivisionName(card);
        }

        private static void RefreshDivisionName(ScoreCard card)
        {
            card.Name.text = card.DivisionTimer > 0
                ? card.DivisionLabel + "  <color=#" + ColorUtility.ToHtmlStringRGB(Color.Lerp(card.Charge.color, Color.white, .38f)) +
                  ">+" + card.DivisionCount + "</color>"
                : card.DivisionLabel;
        }

        private static void TickDivision(ScoreCard card, float dt)
        {
            if (card.DivisionPending)
            {
                card.DivisionPending = false;
                card.DivisionTimer = 1.1f;
                RefreshDivisionName(card);
            }
            if (card.DivisionTimer <= 0) return;
            card.DivisionTimer -= dt;
            if (card.DivisionTimer <= 0) card.Name.text = card.DivisionLabel;
        }

        private static int RelicLevel(float stack) =>
            Mathf.Clamp(Mathf.RoundToInt(stack / 25f), 0, InvitationSkillSO.MaxRelicLevel);

        private static string RelicTitle(FactionSkillSO skill, int level)
        {
            string stage = level < 4 ? $"数量 {level}/4" : $"耐久 {level - 4}/4";
            return $"{skill.skillName}  <size=79%><color={(level < 4 ? "#FFC47C" : "#9BE6D6")}>{stage}</color></size>";
        }

        // A single four-cell render target keeps the original idle poses and aspect ratios.
        // The HUD uses the same standee registry as the plinko slots, not the combat actors.
        private sealed class RelicMeter
        {
            private const int Layer = 31;
            private readonly Image _row;
            private readonly Image[] _fallbacks = new Image[4], _quantity = new Image[4], _durability = new Image[4];
            private readonly RawImage[] _models = new RawImage[4];
            private readonly TextMeshProUGUI[] _missing = new TextMeshProUGUI[4];
            private readonly bool _right;
            private Camera _camera;
            private RenderTexture _target;

            public RelicMeter(Transform body, bool right)
            {
                _right = right;
                _row = Graphic<Image>(body, "RelicMeter");
                _row.enabled = false;
                Place(_row.transform, .412f, .475f, .505f, .488f, right);
                for (int i = 0; i < 4; i++)
                {
                    var icon = _fallbacks[i] = Graphic<Image>(_row.transform, "Relic" + (i + 1));
                    icon.preserveAspect = true;
                    Place(icon.transform, .25f * i, 0, .228f, .77f, right);
                    var model = _models[i] = Graphic<RawImage>(icon.transform, "Model");
                    model.uvRect = new Rect(.25f * i, 0f, .25f, 1f);
                    var square = model.gameObject.AddComponent<AspectRatioFitter>();
                    square.aspectRatio = 1f;
                    square.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
                    _missing[i] = Label(icon.transform, "Tier", 23, TextAlignmentOptions.Center, true);
                    _missing[i].text = new[] { "I", "II", "III", "IV" }[i];
                    _quantity[i] = Strip(i, "Fill", .792f);
                    _durability[i] = Strip(i, "Durability", .909f);
                    _durability[i].color = new Color32(135, 233, 208, 255);
                }
            }

            private Image Strip(int index, string name, float top)
            {
                var well = Graphic<Image>(_row.transform, "Progress");
                well.color = SegmentEmptyColor;
                Place(well.transform, .25f * index, top, .228f, .078f, _right);
                return Graphic<Image>(well.transform, name);
            }

            private void OpenStudio()
            {
                if (UnitStandeeRegistry.CreateStandee == null ||
                    SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return;
                string name = (_right ? "Right" : "Left") + "RelicModels";
                var studio = new GameObject(name + "Camera");
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(studio, _row.gameObject.scene);
                studio.transform.position = new Vector3(0, _right ? 160 : 150, -10);
                _camera = studio.AddComponent<Camera>();
                _camera.orthographic = true;
                _camera.orthographicSize = .5f;
                _camera.cullingMask = 1 << Layer;
                _camera.clearFlags = CameraClearFlags.SolidColor;
                _camera.backgroundColor = Color.clear;
                _camera.allowHDR = false;
                _camera.depth = -3;
                _target = new RenderTexture(512, 128, 16, RenderTextureFormat.ARGB32) { name = name };
                _camera.targetTexture = _target;
                _camera.aspect = 4f;
            }

            private bool ShowModel(int index, UnitDefinitionSO relic)
            {
                if (_camera == null || relic == null) return false;
                var actor = UnitStandeeRegistry.CreateStandee(_camera.transform, relic, Layer, 1f, 1, _right);
                if (actor == null) return false;
                var mesh = actor.GetComponent<MeshFilter>()?.sharedMesh;
                if (mesh == null || mesh.bounds.size.sqrMagnitude < .00001f)
                {
                    actor.SetActive(false);
                    Object.Destroy(actor);
                    return false;
                }

                // All four idle loops rise from the setup pose. The lamp travels furthest
                // (28.3% of its height), so frame the full motion inside each square.
                var bounds = mesh.bounds;
                float bob = bounds.size.y * .30f;
                float scale = .95f / Mathf.Max(bounds.size.x, bounds.size.y + bob);
                var t = actor.transform;
                t.localScale = new Vector3(Mathf.Sign(t.localScale.x) * scale, scale, 1);
                t.localPosition = new Vector3(index - 1.5f, -.5f * bob * scale, 10f)
                    - Vector3.Scale(bounds.center, t.localScale);
                _models[index].texture = _target;
                return true;
            }

            public void Bind(FactionDefinitionSO faction)
            {
                _row.gameObject.SetActive(true);
                OpenStudio();
                bool any = false;
                for (int i = 0; i < 4; i++)
                {
                    var relic = faction.roster[i].summon;
                    bool live = ShowModel(i, relic);
                    any |= live;
                    _models[i].enabled = live;
                    _fallbacks[i].sprite = !live && relic != null ? relic.iconSprite : null;
                    _fallbacks[i].enabled = _fallbacks[i].sprite != null;
                    _missing[i].gameObject.SetActive(!live && !_fallbacks[i].enabled);
                    _quantity[i].color = Accent(faction);
                }
                if (!any) CloseStudio();
                Set(0, 0, faction.factionSkill.ballsRequired);
            }

            private void CloseStudio()
            {
                if (_camera != null)
                {
                    _camera.gameObject.SetActive(false);
                    _camera.targetTexture = null;
                    Object.Destroy(_camera.gameObject);
                    _camera = null;
                }
                if (_target != null)
                {
                    foreach (var model in _models)
                        if (model != null) model.texture = null;
                    _target.Release();
                    Object.Destroy(_target);
                    _target = null;
                }
            }

            public void Hide()
            {
                CloseStudio();
                if (_row != null) _row.gameObject.SetActive(false);
            }

            public void Set(int level, int charge, int required)
            {
                float fraction = Mathf.Clamp01((float)charge / Mathf.Max(1, required));
                for (int i = 0; i < 4; i++)
                {
                    var light = i <= level ? Color.white : new Color(.77f, .8f, .82f, .85f);
                    _models[i].color = _fallbacks[i].color = _missing[i].color = light;
                    Place(_quantity[i].transform, 0, 0, Mathf.Clamp01(level - i + fraction), 1f, _right);
                    Place(_durability[i].transform, 0, 0, Mathf.Clamp01(level - 4 - i + fraction), 1f, _right);
                }
            }
        }

        private readonly TowerFeed[] _towerFeeds = new TowerFeed[2];

        internal void PrepareTowerFeeds(BattleSimulation sim, Camera main, float laneX, float groundY)
        {
            if (_setup == null || _showcase == null || main == null ||
                SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return;
            for (int i = 0; i < 2; i++)
            {
                bool rightTower = i == (int)FactionSide.Right;
                var attackers = rightTower ? _setup.leftFaction : _setup.rightFaction;
                if (attackers == null || attackers.factionSkill == null || attackers.factionSkill.kind != FactionSkillKind.RelicAmplification) continue;
                _towerFeeds[i] = new TowerFeed((RectTransform)transform, main, rightTower ? sim.RightBase : sim.LeftBase,
                    laneX, groundY, rightTower ? _rightThemeColor : _leftThemeColor, Accent(attackers));
            }
            if (_towerFeeds[0] != null || _towerFeeds[1] != null)
                _bus.Subscribe<UnitSpawnedEvent>(OnRelicSpawn);
        }

        private void OnRelicSpawn(UnitSpawnedEvent e)
        {
            if (e.Definition == null || e.Definition.ability != UnitAbility.Relic) return;
            _towerFeeds[e.Side == FactionSide.Left ? 1 : 0]?.SpawnAt(e.X);
        }

        internal void ObserveTowerEntries(BattleSimulation sim)
        {
            // Observe every physics step so a fast relic isn't missed during 4x playback.
            _towerFeeds[0]?.Observe(sim);
            _towerFeeds[1]?.Observe(sim);
        }

        internal void RefreshTowerFeeds(BattleSimulation sim)
        {
            if (_towerFeeds[0] == null && _towerFeeds[1] == null) return;
            float dt = Time.timeScale == 0 ? 0 :
                Time.captureDeltaTime > 0f ? Time.captureDeltaTime : Time.unscaledDeltaTime;
            bool singleFeed = _towerFeeds[0] == null || _towerFeeds[1] == null;
            for (int i = 0; i < 2; ++i) _towerFeeds[i]?.Refresh(sim, dt, singleFeed);
        }

        private void ReleaseTowerFeeds()
        {
            if (_bus != null) _bus.Unsubscribe<UnitSpawnedEvent>(OnRelicSpawn);
            for (int i = 0; i < 2; i++)
            {
                _towerFeeds[i]?.Dispose();
                _towerFeeds[i] = null;
            }
        }

        // This camera watches the same world as the tactical map. It never drives tracking,
        // combat, projectile animation or audio, and is disabled when the tower is clear.
        private sealed class TowerFeed
        {
            private const float Linger = .5f;
            private const float WindowAspect = 2.2f;
            private readonly BaseTowerState _tower;
            private readonly RectTransform _canvas;
            private readonly Camera _main;
            private readonly float _towerWorldX;
            private readonly Camera _camera;
            private readonly RenderTexture _target;
            private readonly CanvasGroup _panel;
            private readonly TextMeshProUGUI _count;
            private readonly Image _flash;
            private readonly Material _hitInk;
            private readonly bool _right;
            private readonly TextMeshProUGUI[] _hits = new TextMeshProUGUI[4];
            private readonly float[] _hitAges = new float[4];
            private int _shown = -1, _slot;
            private bool _pending, _dockRight;
            private float _hold, _highlight, _canvasAspect;

            public TowerFeed(RectTransform canvas, Camera main, BaseTowerState tower, float laneX,
                float groundY, Color defender, Color attacker)
            {
                _canvas = canvas;
                _tower = tower;
                _main = main;
                _towerWorldX = laneX + tower.X;
                _right = tower.Side == FactionSide.Right;
                var root = Graphic<Image>(_canvas, _right ? "RightTowerFeed" : "LeftTowerFeed");
                root.color = Ink;
                _panel = root.gameObject.AddComponent<CanvasGroup>();
                _panel.blocksRaycasts = _panel.interactable = false;
                root.gameObject.SetActive(false);

                var view = Graphic<RawImage>(root.transform, "TowerLive");
                Place(view.transform, .005f, .168f, .99f, .821f);
                var stripe = Graphic<Image>(root.transform, "Team");
                stripe.color = defender;
                Place(stripe.transform, 0, 0, .011f, .17f, _right);
                var live = Label(root.transform, "Live", 18, TextAlignmentOptions.Left, true);
                live.text = "<color=#FF755D>●</color>  " + (_right ? "右塔实况" : "左塔实况");
                Place(live.transform, .031f, .002f, .60f, .16f);
                _count = Label(root.transform, "InRange", 21, TextAlignmentOptions.Right, true);
                _count.color = Color.Lerp(attacker, Color.white, .25f);
                Place(_count.transform, .69f, .002f, .277f, .16f);
                _flash = Graphic<Image>(root.transform, "Impact");
                _flash.color = Color.clear;
                Place(_flash.transform, .005f, .168f, .99f, .821f);
                var font = BattleNumerals.Hit ?? _count.font;
                _hitInk = new Material(font.material) { name = "Tower Loss Numerals" };
                _hitInk.SetFloat("_OutlineWidth", .10f);
                _hitInk.SetColor("_OutlineColor", new Color32(20, 22, 24, 234));
                _hitInk.EnableKeyword("UNDERLAY_ON");
                _hitInk.SetColor("_UnderlayColor", new Color32(15, 18, 20, 215));
                _hitInk.SetFloat("_UnderlayOffsetX", .42f);
                _hitInk.SetFloat("_UnderlayOffsetY", -.58f);
                _hitInk.SetFloat("_UnderlayDilate", .11f);
                for (int i = 0; i < _hits.Length; ++i)
                {
                    var hit = _hits[i] = Label(root.transform, "TowerLoss", 32);
                    hit.font = font;
                    hit.fontSharedMaterial = _hitInk;
                    hit.color = Color.Lerp(attacker, Color.white, .45f);
                    hit.gameObject.SetActive(false);
                }

                _target = new RenderTexture(792, 300, 16, RenderTextureFormat.ARGB32) { name = root.name + "RT" };
                view.texture = _target;
                var studio = new GameObject(root.name + "Camera");
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(studio, root.gameObject.scene);
                _camera = studio.AddComponent<Camera>();
                _camera.enabled = false;
                _camera.orthographic = true;
                _camera.cullingMask = main.cullingMask;
                _camera.clearFlags = CameraClearFlags.SolidColor;
                _camera.backgroundColor = main.backgroundColor;
                _camera.allowHDR = false;
                _camera.depth = -2;
                _camera.targetTexture = _target;
                _camera.aspect = WindowAspect * .99f / .821f;
                float range = _tower.AttackRange;
                // Keep the tower halo, meter and entry boundary in shot even on a short lane.
                _camera.orthographicSize = Mathf.Max(2.54f, (range + 2.6f) / (2f * _camera.aspect));
                float shift = _camera.orthographicSize * _camera.aspect - 1.8f;
                _camera.transform.position = new Vector3(laneX + _tower.X + (_right ? -shift : shift),
                    groundY + _camera.orthographicSize - .68f, main.transform.position.z);
            }

            public void SpawnAt(float x)
            {
                if (Mathf.Abs(_tower.X - x) <= _tower.AttackRange) _pending = true;
            }

            private int Count(BattleSimulation sim)
            {
                int count = 0;
                for (int i = 0; i < sim.Units.Count; i++)
                {
                    var u = sim.Units[i];
                    if (u.Side != _tower.Side && u.IsRelic && u.IsAlive &&
                        Mathf.Abs(_tower.X - u.X) <= _tower.AttackRange) count++;
                }
                return count;
            }

            public void Observe(BattleSimulation sim)
            {
                if (!_pending && !sim.IsEnded && !_panel.gameObject.activeSelf && Count(sim) > 0) _pending = true;
            }

            public void Impact(float damage)
            {
                _pending = true;
                if (damage <= 0f) return;
                _highlight = 1;
                var hit = _hits[_slot];
                hit.text = "-" + Mathf.RoundToInt(damage);
                hit.gameObject.SetActive(true);
                _hitAges[_slot] = 0f;
                _slot = (_slot + 1) % _hits.Length;
            }

            public void Refresh(BattleSimulation sim, float dt, bool singleFeed)
            {
                int count = sim.IsEnded ? 0 : Count(sim);
                if (_pending || count > 0) _hold = Linger;
                else _hold = Mathf.Max(0, _hold - dt);
                _pending = false;
                bool visible = _hold > 0f;
                if (_panel.gameObject.activeSelf != visible)
                {
                    // Choose once per wave. A siege already in the main shot needs
                    // the area above the defenders for their heads and health bars.
                    if (visible)
                    {
                        bool inView = Mathf.Abs(_main.transform.position.x - _towerWorldX)
                            <= _main.orthographicSize * _main.aspect;
                        _dockRight = singleFeed && inView ? !_right : _right;
                        _canvasAspect = 0f;
                    }
                    _panel.gameObject.SetActive(visible);
                    _camera.enabled = visible;
                }
                if (!visible)
                {
                    if (_hold <= 0f && _shown != -1)
                    {
                        _shown = -1;
                        for (int i = 0; i < _hits.Length; ++i) _hits[i].gameObject.SetActive(false);
                    }
                    return;
                }
                if (_shown != count)
                {
                    _shown = count;
                    _count.text = "× " + count;
                }
                var rect = _canvas.rect;
                float aspect = rect.width / Mathf.Max(1, rect.height);
                if (!Mathf.Approximately(_canvasAspect, aspect))
                {
                    _canvasAspect = aspect;
                    float width = Mathf.Min(.23f, .225f * WindowAspect / Mathf.Max(.1f, aspect));
                    Place(_panel.transform, .0125f, PlinkoLayout.BoardHeight + .092f, width, width * aspect / WindowAspect, _dockRight);
                }
                _panel.alpha = Mathf.SmoothStep(0, 1, _hold / .16f);
                _flash.color = new Color(1f, .79f, .45f, .14f * _highlight);
                _highlight = Mathf.Max(0, _highlight - dt * 6f);
                for (int i = 0; i < _hits.Length; ++i)
                {
                    var hit = _hits[i];
                    if (!hit.gameObject.activeSelf) continue;
                    float t = Mathf.Clamp01(_hitAges[i] / Linger);
                    if (t >= 1f) { hit.gameObject.SetActive(false); continue; }
                    float x = .753f - (i % 2) * .154f;
                    Place(hit.transform, x, .49f + (i / 2) * .17f - .258f * t, .194f, .218f, !_right);
                    hit.alpha = Mathf.Clamp01((1f - t) * 3.4f);
                    _hitAges[i] += dt;
                }
            }

            public void Dispose()
            {
                if (_hitInk != null) Object.Destroy(_hitInk);
                if (_camera != null)
                {
                    _camera.enabled = false;
                    _camera.targetTexture = null;
                    Object.Destroy(_camera.gameObject);
                }
                if (_target != null)
                {
                    _target.Release();
                    Object.Destroy(_target);
                }
                if (_panel != null)
                {
                    _panel.gameObject.SetActive(false);
                    Object.Destroy(_panel.gameObject);
                }
            }
        }
    }
}
