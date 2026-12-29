using UnityEngine;
using ArknightsPlinko.Battle;
using ArknightsPlinko.Data;

namespace ArknightsPlinko.Visual
{
    public sealed partial class BattleScenePresenter
    {
        private const string FxRoot = "FactionCombat/";
        private Sprite[] _explosionFrames;
        private Sprite _veil, _bloodStar, _bloodGlint, _bloodBladeHit, _bloodBind, _bloodSlash;
        private Sprite _bloodWake, _bloodRise, _bloodPool;
        private Material _bloodTrail, _bladeTrail;

        private void LoadFactionEffects()
        {
            foreach (var prefab in Resources.LoadAll<GameObject>("BossFX"))
                _bossFx[prefab.name] = prefab;
            _veil = Resources.Load<Sprite>(FxRoot + "Stealth");
            _bloodStar = BloodSprite("01");
            _bloodGlint = BloodSprite("03");
            _bloodRise = BloodSprite("09");
            _bloodWake = BloodSprite("10");
            _bloodSlash = BloodSprite("12");
            _bloodBind = BloodSprite("13_02");
            _bloodPool = BloodSprite("22");
            _bloodBladeHit = BloodSprite("24_2");
            var shot = BloodSprite("21");
            var blade = Resources.Load<Sprite>(FxRoot + "enemy_bldbld_02");
            if (shot != null) _bloodTrail = CreateAlphaTrailMaterial(shot.texture);
            if (blade != null) _bladeTrail = CreateAlphaTrailMaterial(blade.texture);

            // skulsr/fire_10 is a 4x4 sheet, read left to right from the top.
            var sheet = Resources.Load<Texture2D>(FxRoot + "SkullExplosion");
            if (sheet == null) return;
            _explosionFrames = new Sprite[16];
            int w = sheet.width / 4, h = sheet.height / 4;
            for (int i = 0; i < _explosionFrames.Length; i++)
            {
                var rect = new Rect(i % 4 * w, (3 - i / 4) * h, w, h);
                _explosionFrames[i] = Sprite.Create(sheet, rect, Vector2.one * 0.5f, w, 0, SpriteMeshType.FullRect);
                _explosionFrames[i].name = "SkullExplosion_" + i;
            }
        }

        private static Sprite BloodSprite(string id) => Resources.Load<Sprite>(FxRoot + "enemy_bldkgt_" + id);

        private void ClearFactionEffects()
        {
            foreach (var b in _bursts) SafeDestroy(b.Root);
            _bursts.Clear();
            _bossFx.Clear();
            _bladeTrail = _bloodTrail = null; // Materials are owned by the presenter.
            if (_explosionFrames == null) return;
            foreach (var frame in _explosionFrames) SafeDestroy(frame);
            _explosionFrames = null;
        }

        private void SkullExplosion(Vector3 pos, float size)
        {
            SpawnBurstVfx(pos, _explosionFrames[0], Color.white, size, size * 1.14f, 0.58f, 0, false,
                0f, Vector2.up * 0.6f, fadeDelayRatio: 1f, sortingOrder: 554, frames: _explosionFrames);
            SpawnBurstVfx(pos, fxHitShockRingSprite, new Color(1, 0.66f, 0.21f, 0.86f),
                0.25f, size, 0.23f, 0, false, 0);
        }

        // At the first OnAttack, the two muzzle bones are at (+257,401) and (+218,351)
        // in the unscaled skeleton. Shift only the rendered flight, keeping the landing point fixed.
        private static Vector3 LaunchOffset(ProjectileState shot, out float angle)
        {
            angle = shot.FlightAngleDeg;
            if (!shot.AppliesFracture && !shot.IsBloodShot) return Vector3.zero;
            float x = shot.AppliesFracture ? 2.0f : 1.4f;
            float y = shot.AppliesFracture ? 2.18f : 0.72f;
            x = Mathf.Min(x, Mathf.Abs(shot.TargetX - shot.StartX) * 0.65f);
            float dx = shot.TargetX - shot.StartX - x * shot.Direction;
            float dy = shot.EndYOffset - shot.StartYOffset - y + 4f * shot.ArcHeight * (1f - 2f * shot.FlightProgress);
            angle = Mathf.Atan2(dy, dx) * Mathf.Rad2Deg;
            return new Vector3(x * shot.Direction, y, 0) * (1f - shot.FlightProgress);
        }

        private void BloodImpact(Vector3 pos, int dir, HitEffectKind kind)
        {
            bool bleed = kind == HitEffectKind.BloodBind;
            float size = bleed ? 0.85f : 1.84f;
            SpawnBurstVfx(pos, _bloodStar ?? GetSparkSprite(), Color.white, 0.44f, size, 0.25f, 0, false);
            SpawnBurstVfx(pos, _bloodBladeHit ?? fxHitMeleeSlashSprite, new Color(1f, 0.065f, 0.14f),
                size * 0.62f, size * 1.18f, 0.23f, 0, false, dir > 0 ? 14 : 100);
            if (bleed) return;
            SpawnBurstVfx(pos, _bloodGlint ?? fxAttackHitSprite, new Color(1, 0.64f, 0.64f),
                0.25f, 1.48f, 0.16f, 0, true, 15f * dir);
            if (_bloodSlash != null)
                SpawnBurstVfx(pos, _bloodSlash, new Color(0.72f, 0.01f, 0.08f, 0.8f),
                    0.35f, 1.32f, 0.26f, 0, false, dir > 0 ? 155 : 25, new Vector2(dir * 2.3f, 0.6f));
        }

        private void AttachBladeTrail(Transform root)
        {
            var tail = new GameObject("BloodBladeTrail") { layer = BattleVfxLayer };
            tail.transform.SetParent(root, false);
            tail.transform.localPosition = Vector3.up * 0.73f;
            var trail = tail.AddComponent<TrailRenderer>();
            trail.sharedMaterial = _bladeTrail;
            trail.time = 0.48f;
            trail.minVertexDistance = 0.035f;
            trail.startWidth = 0.46f;
            trail.endWidth = 0.06f;
            trail.startColor = new Color(0.8f, 0.02f, 0.1f, 0.94f);
            trail.endColor = new Color(0.43f, 0, 0.04f, 0);
            trail.sortingOrder = 315;
        }

        private const string ReunionArcher = "enemy_1003_ncbow";
        private const string ArmorlessArcher = "enemy_1179_aruarw";
        private const string SponsorBuff = "enemy_byokai_die_buff";
        private const string SponsorBurst = "enemy_byokai_die_start";

        // Match the attack and projectile references on the local enemy prefabs, regardless of team.
        private bool TroopImpact(string source, Vector3 world, int dir)
        {
            switch (source)
            {
                case "enemy_1002_nsabr":
                case "enemy_1006_shield":
                case "enemy_1099_nbkght":
                    return Flash("common_enemy_hit_01", world, 0.3f, 1.55f, dir);
                case "enemy_1102_sdkght":
                    return Flash("enemy_sdkght_attack_01_hit", world, 0.8f, 1.5f, dir);
                case ReunionArcher:
                    return Flash("common_hit_01", world, 0.7f, 1.4f, dir);
                case ArmorlessArcher:
                    return Flash("enemy_aruarw_attack_hit_01", world, 0.55f, 1.4f, dir);
                default: return false;
            }
        }

        private bool AttachArcherTrail(ProjectileState shot, GameObject root, ProjectileViewEntry entry)
        {
            bool armorless = shot.SourceDefinitionId == ArmorlessArcher;
            if (!armorless && shot.SourceDefinitionId != ReunionArcher) return false;
            Vector3 start = new Vector3(_laneOriginX + shot.StartX, _laneBaseY + shot.StartYOffset);
            if (_unitViews.TryGetValue(shot.SourceUnitId, out var owner) && owner.Visual is ICombatVisual combat &&
                combat.TryGetAnchor("Muzzle", out var muzzle))
            {
                entry.BowOffset = muzzle - start;
                start = muzzle;
            }
            root.transform.position = start;
            if (armorless) Flash("enemy_aruarw_attack_start_01", start, 0.5f, 1.4f, shot.Direction);
            var trail = CreateFx(armorless ? "enemy_aruarw_attack_trail_01" : "common_gongjian_trail_01",
                root.transform, start, 1f, 1);
            return trail != null;
        }

        private void SyncFactionEffects(UnitViewEntry entry, BattleUnitState unit)
        {
            LoopFx(ref entry.InvincibleFx, entry, unit.IsInvincible, "common_invincible_01", .24f, 2.85f);
            // The cleaner has a native override on Talent/Invisible. Do not
            // superimpose the Reunion concealment mesh or blue fallback veil.
            if (!unit.IsCleaner)
                LoopFx(ref entry.StealthFx, entry, unit.CanFight && unit.Hidden, "common_invisible",
                    0f, unit.IsEmber || unit.IsRelic ? .72f : entry.IsBoss ? 2.25f : 1.65f);
            if (!unit.IsCleaner && !unit.IsEmber && _veil != null && unit.Hidden && entry.Veil == null && entry.StealthFx == null)
            {
                float size = entry.IsBoss ? 3.55f : 2.4f;
                entry.Veil = StatusSprite(entry, "Stealth", _veil, size * 0.48f, size, size);
                entry.Veil.sortingOrder = 310;
            }
            if (entry.Veil != null)
            {
                entry.Veil.enabled = unit.CanFight && unit.Hidden;
                entry.Veil.color = new Color(0.68f, 0.82f, 1f, 0.46f + 0.08f * Mathf.Sin(Time.time * 5f));
            }

            // Stun belongs to the affected unit, independently of the caster or damage ticks.
            LoopFx(ref entry.StunFx, entry, unit.CanFight && unit.Stun > 0f && unit.PalsyRemaining <= 0f, "buff_stun",
                entry.BarY + (entry.HpFill != null ? 0.48f : 0f), entry.IsBoss ? 1.65f : 1.45f);
            bool bound = unit.CanFight && unit.Bleed > 0;
            if (bound && entry.BindFx == null)
                Flash(KnightFx + "skill_01_hit_01", entry.LastWorldPos + Vector3.up, 1.2f);
            LoopFx(ref entry.BindFx, entry, bound, BindLoop, 0, entry.IsBoss ? 1.65f : 1.25f);
            if (unit.IsBlade && _bossFx.ContainsKey(BladeFx + "move_01"))
            {
                SyncBlade(entry, unit);
                return;
            }
            if (unit.IsKnight && _bossFx.ContainsKey(KnightFx + "reborn_loop_01") ||
                unit.IsSkull && _bossFx.ContainsKey("skulsr_attack_01_start"))
            {
                SyncNativeBoss(entry, unit);
                if (unit.Mode != AttackMode.Grenade) return;
                entry.WasEnraged = unit.Enraged;
            }
            Vector3 pos = entry.LastWorldPos;
            if (unit.IsBlade && !unit.IsAlive && !entry.IsDying)
                BloodImpact(pos + Vector3.up * 0.72f, -unit.ForwardDirection, HitEffectKind.BloodBind);
            if (!unit.IsSkull && !unit.IsKnight || !unit.IsAlive) return;
            int dir = unit.ForwardDirection;
            if (unit.Enraged && !entry.WasEnraged)
            {
                entry.WasEnraged = true;
                SpawnBurstVfx(pos + Vector3.up, fxHitBlastSparkSprite, new Color(1, 0.35f, 0.12f),
                    0.5f, 3.4f, 0.4f, 0, false, 0);
            }
            if (unit.Reviving && entry.LastPhase != UnitActionPhase.Reviving)
            {
                if (_bloodPool != null)
                    SpawnBurstVfx(pos, _bloodPool, Color.white, 1f, 3.5f, 5f, 0, false, 0,
                        fadeDelayRatio: 0.85f, sortingOrder: 18);
            }
            if (unit.ReturnedBlades != entry.ReturnedBlades || entry.LastPhase == UnitActionPhase.Reviving && unit.SecondForm)
            {
                entry.ReturnedBlades = unit.ReturnedBlades;
                if (_bloodRise != null)
                    SpawnBurstVfx(pos + Vector3.up, _bloodRise, Color.white, 1.6f, 3.3f, 0.56f, 0, false,
                        90f, Vector2.up * 1.8f);
            }
            if (entry.LastPhase != UnitActionPhase.Windup || unit.Phase != UnitActionPhase.Cooldown) return;
            switch (unit.Mode)
            {
                case AttackMode.Grenade:
                    SpawnBurstVfx(pos + new Vector3(2f * dir, 3.13f), fxHitBlastSparkSprite,
                        Color.white, 0.38f, 1.1f, 0.15f, 0, true, 32f * dir);
                    SpawnBurstVfx(pos + new Vector3(1.7f * dir, 2.74f), fxHitBlastSmokeSprite,
                        new Color(1, 0.89f, 0.7f, 0.6f), 0.35f, 1f, 0.28f, 0, false);
                    break;
                case AttackMode.Slam:
                    if (_explosionFrames != null) SkullExplosion(pos + new Vector3(dir * 1.6f, 0.64f), 2.3f);
                    break;
                case AttackMode.BloodBind:
                    SpawnBurstVfx(pos + new Vector3(2.13f * dir, 2.34f), _bloodStar,
                        Color.white, 0.4f, 2.6f, 0.4f, 0, false);
                    break;
                case AttackMode.BloodShot:
                    if (_bloodWake != null)
                        SpawnBurstVfx(pos + new Vector3(1.4f * dir, 1.67f), _bloodWake,
                            Color.white, 0.8f, 2.3f, 0.25f, 0, false, dir > 0 ? 180 : 0);
                    break;
            }
        }
    }
}
