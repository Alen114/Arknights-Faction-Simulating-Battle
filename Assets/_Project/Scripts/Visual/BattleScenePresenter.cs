using System.Collections.Generic;
using UnityEngine;
using ArknightsPlinko.Battle;
using ArknightsPlinko.Core;
using ArknightsPlinko.Data;

namespace ArknightsPlinko.Visual
{
    public sealed class BattleScenePresenter : MonoBehaviour
    {
        private const int BattleBackgroundLayer = 12;
        private const int BattleVfxLayer = 14;

        private sealed class UnitViewEntry
        {
            public IUnitVisual Visual;
            public SpriteRenderer HpFill;
            public SpriteRenderer ShieldFill;
            public UnitActionPhase LastPhase;
            public int LastAttackCycle;
        }

        private static Sprite _sharedWhiteSprite;

        private BattleSimulation _sim;
        private MatchEventBus _bus;
        private float _laneOriginX;
        private float _laneBaseY;

        private readonly Dictionary<int, UnitViewEntry> _unitViews = new Dictionary<int, UnitViewEntry>();
        private readonly Dictionary<int, GameObject> _projectileViews = new Dictionary<int, GameObject>();
        private readonly HashSet<int> _seenScratch = new HashSet<int>();
        private readonly List<int> _removeScratch = new List<int>();
        private GameObject _leftBaseObj;
        private GameObject _rightBaseObj;

        public MatchEventBus EventBus => _bus;
        public int ActiveUnitViewCount => _unitViews.Count;
        public int ActiveProjectileViewCount => _projectileViews.Count;

        public void Initialize(BattleSimulation sim, MatchEventBus bus, Color leftColor, Color rightColor, float laneOriginX = 0f, float laneBaseY = 0f)
        {
            ClearAll();
            _sim = sim;
            _bus = bus;
            _laneOriginX = laneOriginX;
            _laneBaseY = laneBaseY;

            if (_sim != null)
            {
                _leftBaseObj = BuildBaseMarker("LeftBaseTower", _laneOriginX, _laneBaseY, leftColor);
                _rightBaseObj = BuildBaseMarker("RightBaseTower", _laneOriginX + _sim.LaneLength, _laneBaseY, rightColor);
            }
        }

        public void SyncFromSimulation()
        {
            if (_sim == null) return;

            SyncUnits();
            SyncProjectiles();
        }

        public void ClearAll()
        {
            foreach (KeyValuePair<int, UnitViewEntry> kvp in _unitViews)
            {
                if (kvp.Value.Visual != null && kvp.Value.Visual.RootObject != null)
                {
                    SafeDestroy(kvp.Value.Visual.RootObject);
                }
            }
            _unitViews.Clear();

            foreach (KeyValuePair<int, GameObject> kvp in _projectileViews)
            {
                if (kvp.Value != null)
                {
                    SafeDestroy(kvp.Value);
                }
            }
            _projectileViews.Clear();

            if (_leftBaseObj != null)
            {
                SafeDestroy(_leftBaseObj);
                _leftBaseObj = null;
            }
            if (_rightBaseObj != null)
            {
                SafeDestroy(_rightBaseObj);
                _rightBaseObj = null;
            }
        }

        private void SyncUnits()
        {
            _seenScratch.Clear();
            IReadOnlyList<BattleUnitState> units = _sim.Units;

            for (int i = 0; i < units.Count; i++)
            {
                BattleUnitState u = units[i];
                _seenScratch.Add(u.UnitId);

                if (!_unitViews.TryGetValue(u.UnitId, out UnitViewEntry entry))
                {
                    entry = CreateUnitEntry(u);
                    _unitViews[u.UnitId] = entry;
                }

                entry.Visual.SetWorldPosition(_laneOriginX + u.X, _laneBaseY + u.VisualYOffset);
                bool skillActive = u.Side == FactionSide.Left ? _sim.LeftSkill.IsActive : _sim.RightSkill.IsActive;
                entry.Visual.SetBuffHighlight(u.IsAlive && skillActive);

                if (u.Phase == UnitActionPhase.Dead)
                {
                    if (entry.LastPhase != UnitActionPhase.Dead)
                    {
                        entry.Visual.PlayDie();
                    }
                    entry.LastAttackCycle = u.AttackCycleId;
                }
                else if (u.AttackCycleId != entry.LastAttackCycle)
                {
                    entry.LastAttackCycle = u.AttackCycleId;
                    entry.Visual.PlayAttack(u.Definition.attackInterval);
                }
                else if (u.Phase != entry.LastPhase && u.Phase == UnitActionPhase.Move)
                {
                    entry.Visual.PlayMove();
                }

                entry.LastPhase = u.Phase;
                UpdateUnitBars(entry, u);
            }

            _removeScratch.Clear();
            foreach (int id in _unitViews.Keys)
            {
                if (!_seenScratch.Contains(id)) _removeScratch.Add(id);
            }
            for (int i = 0; i < _removeScratch.Count; i++)
            {
                int id = _removeScratch[i];
                UnitViewEntry entry = _unitViews[id];
                if (entry.Visual != null && entry.Visual.RootObject != null)
                {
                    SafeDestroy(entry.Visual.RootObject);
                }
                _unitViews.Remove(id);
            }
        }

        private void SyncProjectiles()
        {
            _seenScratch.Clear();
            IReadOnlyList<ProjectileState> projectiles = _sim.Projectiles;
            Sprite whiteSprite = GetWhiteSprite();

            for (int i = 0; i < projectiles.Count; i++)
            {
                ProjectileState p = projectiles[i];
                _seenScratch.Add(p.ProjectileId);
                if (!_projectileViews.TryGetValue(p.ProjectileId, out GameObject obj))
                {
                    obj = new GameObject("Projectile_" + p.ProjectileId);
                    obj.transform.SetParent(transform, false);
                    obj.layer = BattleVfxLayer;
                    SpriteRenderer sr = obj.AddComponent<SpriteRenderer>();
                    sr.sprite = whiteSprite;
                    sr.color = p.Side == FactionSide.Left ? new Color(0.8f, 1f, 0.4f) : new Color(1f, 0.72f, 0.25f);
                    sr.sortingOrder = 480;
                    obj.transform.localScale = new Vector3(0.45f, 0.1f, 1f);
                    _projectileViews[p.ProjectileId] = obj;
                }

                obj.transform.position = new Vector3(_laneOriginX + p.X, _laneBaseY + p.VisualYOffset + 0.55f, 0f);
            }

            _removeScratch.Clear();
            foreach (int id in _projectileViews.Keys)
            {
                if (!_seenScratch.Contains(id)) _removeScratch.Add(id);
            }
            for (int i = 0; i < _removeScratch.Count; i++)
            {
                int id = _removeScratch[i];
                if (_projectileViews[id] != null)
                {
                    SafeDestroy(_projectileViews[id]);
                }
                _projectileViews.Remove(id);
            }
        }

        private UnitViewEntry CreateUnitEntry(BattleUnitState u)
        {
            IUnitVisual visual = UnitVisualFactory.CreateVisual(transform, u.Definition, u.Side);
            visual.PlayMove();

            Sprite whiteSprite = GetWhiteSprite();
            Transform root = visual.RootObject.transform;

            bool usesSpine = u.Definition != null
                && u.Definition.spineAnimationMap != null
                && u.Definition.spineAnimationMap.skeletonDataAsset != null;
            float hpBarY = usesSpine
                ? Mathf.Max(1.75f, 3.2f * u.Definition.visualScale)
                : 1.45f * u.Definition.visualScale;

            GameObject hpBar = new GameObject("HpBar");
            hpBar.transform.SetParent(root, false);
            hpBar.transform.localPosition = new Vector3(0f, hpBarY, 0f);
            hpBar.layer = BattleVfxLayer;
            SpriteRenderer hpFill = hpBar.AddComponent<SpriteRenderer>();
            hpFill.sprite = whiteSprite;
            hpFill.color = u.Side == FactionSide.Left ? new Color(0.35f, 0.85f, 0.4f) : new Color(0.95f, 0.35f, 0.3f);
            hpFill.sortingOrder = 500;

            GameObject shieldBar = new GameObject("ShieldBar");
            shieldBar.transform.SetParent(root, false);
            shieldBar.transform.localPosition = new Vector3(0f, hpBarY + 0.11f, 0f);
            shieldBar.layer = BattleVfxLayer;
            SpriteRenderer shieldFill = shieldBar.AddComponent<SpriteRenderer>();
            shieldFill.sprite = whiteSprite;
            shieldFill.color = new Color(0.3f, 0.78f, 1f);
            shieldFill.sortingOrder = 501;

            return new UnitViewEntry
            {
                Visual = visual,
                HpFill = hpFill,
                ShieldFill = shieldFill,
                LastPhase = UnitActionPhase.Move,
                LastAttackCycle = 0
            };
        }

        private static void UpdateUnitBars(UnitViewEntry entry, BattleUnitState u)
        {
            float hpRatio = u.MaxHp > 0f ? Mathf.Clamp01(u.CurrentHp / u.MaxHp) : 0f;
            entry.HpFill.transform.localScale = new Vector3(0.8f * hpRatio, 0.08f, 1f);
            entry.HpFill.enabled = u.IsAlive;

            float shieldRatio = u.MaxShield > 0f ? Mathf.Clamp01(u.CurrentShield / u.MaxShield) : 0f;
            entry.ShieldFill.transform.localScale = new Vector3(0.8f * shieldRatio, 0.06f, 1f);
            entry.ShieldFill.enabled = u.IsAlive && u.CurrentShield > 0f;
        }

        private GameObject BuildBaseMarker(string markerName, float x, float y, Color color)
        {
            GameObject go = new GameObject(markerName);
            go.transform.SetParent(transform, false);
            go.transform.position = new Vector3(x, y + 1.4f, 0f);
            go.transform.localScale = new Vector3(1.2f, 2.8f, 1f);
            go.layer = BattleBackgroundLayer;
            SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = GetWhiteSprite();
            sr.color = color;
            sr.sortingOrder = 10;
            return go;
        }

        private static Sprite GetWhiteSprite()
        {
            if (_sharedWhiteSprite != null) return _sharedWhiteSprite;
            Texture2D tex = new Texture2D(4, 4, TextureFormat.RGBA32, false);
            Color[] cols = new Color[16];
            for (int i = 0; i < 16; i++) cols[i] = Color.white;
            tex.SetPixels(cols);
            tex.Apply();
            _sharedWhiteSprite = Sprite.Create(tex, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 4f);
            return _sharedWhiteSprite;
        }

        private static void SafeDestroy(Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) Destroy(obj);
            else DestroyImmediate(obj);
        }
    }
}
