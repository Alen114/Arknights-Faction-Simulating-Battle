using System.Collections.Generic;
using ArknightsPlinko.Battle;
using ArknightsPlinko.Data;
using UnityEngine;

namespace ArknightsPlinko.Visual
{
    public interface ITerraMount
    {
        Vector2 BodySize { get; }
        bool TryGetMount(string boneName, out Vector3 position, out float localAngle);
    }

    public sealed partial class BattleScenePresenter
    {
        private Sprite _igniterBolt;
        private Sprite _fireFalloff;
        private const string Leader = "enemy_ncrmcr_";
        private const string Wolf = "enemy_wlfmster_";
        private const string Igniter = "enemy_1290_duflm_";
        private readonly Dictionary<int, ReedTile> _reedTiles = new Dictionary<int, ReedTile>();
        private readonly List<int> _coolTiles = new List<int>();

        private void LoadTerraEffects()
        {
            foreach (var fx in Resources.LoadAll<GameObject>("TerraFX")) _bossFx[fx.name] = fx;
            foreach (var fx in Resources.LoadAll<GameObject>("TerraExtras")) _bossFx[fx.name] = fx;
            LoadScorchGauge();
            // Use the same soft-edged sprite as the native ember glow. Overlap
            // footprints so the heat reads as one patch even between flame frames.
            if (_fireFalloff == null && _bossFx.TryGetValue("enemy_duskls_idle_2", out var glow))
            {
                foreach (var r in glow.GetComponentsInChildren<Renderer>(true))
                {
                    var mask = r.sharedMaterial != null ? r.sharedMaterial.mainTexture as Texture2D : null;
                    if (mask == null || mask.name != "star_02") continue;
                    _fireFalloff = Sprite.Create(mask, new Rect(0, 0, mask.width, mask.height),
                        Vector2.one * .5f, mask.width, 0, SpriteMeshType.FullRect);
                    break;
                }
            }
            var tex = Resources.Load<Texture2D>("TerraProjectiles/projectile_crossbow_new");
            if (tex != null)
                _igniterBolt = Sprite.Create(tex, new Rect(1, 1, 64, 64), Vector2.one * .5f, 100f, 0, SpriteMeshType.FullRect);
        }

        private void ClearTerraEffects()
        {
            foreach (var tile in _reedTiles.Values) SafeDestroy(tile.Root);
            _reedTiles.Clear();
            if (_igniterBolt != null) SafeDestroy(_igniterBolt);
            _igniterBolt = null;
            if (_fireFalloff != null) SafeDestroy(_fireFalloff);
            _fireFalloff = null;
            _epBackground = null;
            _epMaterial = null;
        }

        private sealed class ReedTile
        {
            public GameObject Root;
            public ParticleSystem[] Emitters;
            public SpriteRenderer Heat;
            public float Left = float.PositiveInfinity;
            public float Right = float.NegativeInfinity;
            public float Cooling = -1f;
        }

        private void SyncFires(float dt)
        {
            // A moving front can cover part of a cell. Share the emitters where
            // fire from the faction skill, crossbows and the leader overlaps.
            foreach (var fire in _sim.Fields)
            {
                float left = Mathf.Max(0, fire.X - fire.Radius);
                float right = Mathf.Min(_sim.LaneLength, fire.X + fire.Radius);
                for (int i = Mathf.FloorToInt(left); i < right; ++i)
                {
                    if (!_reedTiles.TryGetValue(i, out var tile))
                    {
                        var root = CreateFx(i % 2 == 0 ? "mapeff_reed_fire_02" : "mapeff_reed_fire_04",
                            transform, Vector3.zero, 1, 1);
                        if (root == null) continue;
                        tile = FitReedFire(root, i);
                        _reedTiles.Add(i, tile);
                    }
                    tile.Left = Mathf.Min(tile.Left, Mathf.Max(i, left));
                    tile.Right = Mathf.Max(tile.Right, Mathf.Min(i + 1, right));
                }
            }

            _coolTiles.Clear();
            foreach (var item in _reedTiles)
            {
                var tile = item.Value;
                if (tile.Left < tile.Right)
                {
                    if (tile.Cooling >= 0)
                        foreach (var ps in tile.Emitters) ps.Play(false);
                    tile.Cooling = -1f;
                    float width = tile.Right - tile.Left;
                    tile.Root.transform.position = new Vector3(_laneOriginX + (tile.Left + tile.Right) * .5f,
                        _laneBaseY + .02f, 0);
                    tile.Root.transform.localScale = new Vector3(width, Mathf.Lerp(width, Mathf.Sqrt(width), .35f), 1);
                    tile.Left = float.PositiveInfinity;
                    tile.Right = float.NegativeInfinity;
                }
                else
                {
                    if (tile.Cooling < 0)
                    {
                        foreach (var ps in tile.Emitters) ps.Stop(false, ParticleSystemStopBehavior.StopEmitting);
                        tile.Cooling = 0;
                    }
                    tile.Cooling += dt;
                    if (tile.Cooling >= .85f)
                    {
                        SafeDestroy(tile.Root);
                        _coolTiles.Add(item.Key);
                        continue;
                    }
                }
                if (tile.Heat != null)
                    tile.Heat.color = new Color(.46f, .117f, .046f, .77f * Mathf.Clamp01(1f - tile.Cooling / .45f));
            }
            foreach (int i in _coolTiles) _reedTiles.Remove(i);
        }

        // Side view of the native map effect. Put the tallest flames behind
        // the silhouettes and use a low pass of the same flipbook at the feet.
        private ReedTile FitReedFire(GameObject root, int cell)
        {
            var tile = new ReedTile { Root = root };
            foreach (var mesh in root.GetComponentsInChildren<MeshRenderer>(true))
                mesh.enabled = false;
            if (_fireFalloff != null)
            {
                var footprint = new GameObject("ReedHeat") { layer = BattleVfxLayer };
                footprint.transform.SetParent(root.transform, false);
                footprint.transform.localScale = new Vector3(2.6f, .74f, 1);
                tile.Heat = footprint.AddComponent<SpriteRenderer>();
                tile.Heat.sprite = _fireFalloff;
                tile.Heat.sortingOrder = 12;
            }
            foreach (var ps in root.GetComponentsInChildren<ParticleSystem>(true))
            {
                bool flame = ps.name.StartsWith("fire");
                if (flame)
                {
                    var fringe = Instantiate(ps, ps.transform.parent, false);
                    fringe.name = "ReedFringe";
                    FitReedEmitter(fringe, cell, true, true);
                }
                FitReedEmitter(ps, cell, flame, false);
            }
            tile.Emitters = root.GetComponentsInChildren<ParticleSystem>(true);
            return tile;
        }

        private static void FitReedEmitter(ParticleSystem ps, int cell, bool flame, bool front)
        {
            ps.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
            ps.randomSeed = (uint)(173 + cell * 113 + (front ? 11 : flame ? 3 : 7));
            ps.transform.localPosition += Vector3.up * (front ? .05f : .125f);
            var main = ps.main;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(.95f, front ? .055f : .12f, .01f);
            var rise = ps.velocityOverLifetime;
            rise.enabled = true;
            rise.space = ParticleSystemSimulationSpace.Local;
            rise.x = new ParticleSystem.MinMaxCurve(-.16f, .33f);
            rise.y = flame ? new ParticleSystem.MinMaxCurve(front ? .17f : .42f, front ? .32f : .84f)
                : new ParticleSystem.MinMaxCurve(.78f, 2.25f);
            rise.z = new ParticleSystem.MinMaxCurve(0, 0);
            var emission = ps.emission;
            if (flame)
            {
                float height = 1.2f + (cell * 17 % 7) * .14f;
                main.startSize3D = true;
                main.startSizeX = front ? new ParticleSystem.MinMaxCurve(.32f, .64f)
                    : new ParticleSystem.MinMaxCurve(.68f, 1.06f);
                main.startSizeY = front ? new ParticleSystem.MinMaxCurve(.3f, .62f)
                    : new ParticleSystem.MinMaxCurve(.83f, height);
                main.startLifetime = front ? new ParticleSystem.MinMaxCurve(.26f, .45f)
                    : new ParticleSystem.MinMaxCurve(.41f, .7f);
                main.startRotation = new ParticleSystem.MinMaxCurve(-.22f, .16f);
                emission.rateOverTime = front ? 17 : 15 + (cell * 3 % 5);
            }
            else
            {
                main.startLifetime = new ParticleSystem.MinMaxCurve(.43f, .83f);
                main.startSize = new ParticleSystem.MinMaxCurve(.045f, .117f);
                emission.rateOverTime = 5;
            }
            var renderer = ps.GetComponent<ParticleSystemRenderer>();
            renderer.sortingOrder = front ? 420 : flame ? 220 : 424;
            if (front)
            {
                var tint = new MaterialPropertyBlock();
                tint.SetVector("_TintColor", new Vector4(1.06f, .76f, .46f, .44f));
                renderer.SetPropertyBlock(tint);
            }
            ps.Simulate(.47f + (cell * 37 % 13) * .023f, false, true);
            ps.Play(false);
        }

        private void OnTerraEvent(TerraEvent e)
        {
            var pos = new Vector3(_laneOriginX + e.X, _laneBaseY + e.Y, 0);
            int dir = e.Side == FactionSide.Left ? 1 : -1;
            switch (e.Cue)
            {
                case TerraCue.Detonate:
                    // The native burst was fitted at scale .91 for a 1.5-tile radius.
                    float scale = e.Radius > 0f ? .91f * e.Radius / 1.5f : .91f;
                    var nova = CreateFx(Leader + "skill_01_range_01", transform, pos + Vector3.up * .9f, scale, 1);
                    if (nova == null) break;
                    // The original marks the impacted grid with a cross of square billboards.
                    // Preserve its mesh flash, smoke and trails in the side-on arena.
                    foreach (var layer in nova.GetComponentsInChildren<ParticleSystemRenderer>())
                        if (layer.name == "bg_01" && layer.renderMode != ParticleSystemRenderMode.Mesh)
                            layer.enabled = false;
                    _bursts.Add(new Burst { Root = nova, Remaining = .95f });
                    break;
                case TerraCue.Ignite: Flash(Igniter + "die_01", pos + Vector3.up * .69f, .84f, 1.06f); break;
                case TerraCue.Shield: Flash(Leader + "skill_02_start_01", pos, 1.4f, 2.1f, dir); break;
                case TerraCue.Kindle:
                    Flash(Leader + "skill_03_range_out_01", pos + Vector3.up * .04f, .82f, .65f, dir);
                    break;
                case TerraCue.Car: Flash("enemy_sgcar_die_2", pos, 1.2f, 1.15f, dir); break;
            }
        }

        // Use the skeleton alone. A weapon at full extension, a shield, or another
        // effect parented to the unit must not inflate the burst to screen size.
        private static float ScorchSpan(UnitViewEntry target)
        {
            if (target == null) return 2.25f;
            float rest = target.VisualScale * (target.IsBoss ? 4.6f : 3.95f);
            Vector2 body = target.Visual is ITerraMount mount ? mount.BodySize : Vector2.zero;
            if (body.y < .1f) return rest;
            float height = Mathf.Clamp(body.y, rest * .72f, rest * 1.28f);
            return height + .25f * Mathf.Clamp(body.x - height, 0f, height * .7f);
        }

        private bool ScorchImpact(UnitViewEntry target, Vector3 feet, int dir)
        {
            float span = ScorchSpan(target);
            if (target != null) target.ScorchSize = span;
            // The one-shot stays at the impact even if the victim dies this tick.
            return Flash("common_firedamage_hit", feet + Vector3.up * (.43f * span),
                .92f, span * .82f, dir);
        }

        private bool TerraImpact(HitEffectKind kind, string source, Vector3 pos, int dir)
        {
            switch (kind)
            {
                case HitEffectKind.Execution: return Flash("enemy_sgkill_attack_01_hit", pos, .76f, 1.66f, dir);
                case HitEffectKind.Dominion: return Flash(Leader + "skill_01_hit_01", pos, .85f, 1.1f, dir);
                case HitEffectKind.Ignition: return Flash(Igniter + "die_hit_01", pos, .8f, 1, dir);
                case HitEffectKind.Terror: return Flash(Wolf + "a_skill_end_buff_hit", pos - Vector3.up * .86f, .85f, 1.32f, dir);
                case HitEffectKind.WolfSecond: return Flash(Wolf + "b_attack_01_hit_02", pos, .62f, 1.05f, dir);
                case HitEffectKind.LeaderSpear: return Flash(Leader + "attack_hit_01", pos, .84f, 1.38f, dir);
                case HitEffectKind.LeaderSweep: return Flash(Leader + "attack_hit_02_01", pos, .78f, 1.32f, dir);
                case HitEffectKind.LeaderThrust: return Flash(Leader + "attack_hit_02_02", pos, .78f, 1.32f, dir);
            }
            switch (source)
            {
                case "enemy_1288_duskls": return Flash("enemy_duskls_attack_hit", pos, .55f, 1, dir);
                case "enemy_1290_duflm": return Flash(Igniter + "attack_hit_01", pos, .65f, 1, dir);
                case "enemy_1292_duskld": return Flash("enemy_duskld_attack_hit", pos, .7f, 1.15f, dir);
                case "enemy_1536_ncrmcr": return Flash(Leader + "attack_hit_01", pos, 1, 1.15f, dir);
                case "enemy_1277_sgman": return Flash("enemy_sgman_attack_hit_01", pos, .55f, 1, dir);
                case "enemy_1280_sgmag": return Flash("enemy_sgmag_attack_hit", pos, .65f, 1, dir);
                case "enemy_1281_sgcar": return Flash("enemy_sgcar_hit", pos, .65f, 1.25f, dir);
                case "enemy_1283_sgkill": return Flash("enemy_sgkill_attack_01_hit", pos, .7f, 1.2f, dir);
                case "enemy_1535_wlfmster": return Flash(Wolf + "b_attack_01_hit", pos, .62f, 1.05f, dir);
                default: return false;
            }
        }

        private static string Muzzle(string id)
        {
            switch (id)
            {
                case "enemy_1280_sgmag": return "C_Muzzle";
                case "enemy_1290_duflm":
                case "enemy_1536_ncrmcr":
                case "enemy_1283_sgkill": return "Muzzle";
                default: return null;
            }
        }

        private bool TerraTrail(ProjectileState shot, GameObject root, out ProjectileViewEntry entry)
        {
            entry = null;
            string key;
            switch (shot.SourceDefinitionId)
            {
                case "enemy_1290_duflm": key = Igniter + "attack_trail"; break;
                case "enemy_1536_ncrmcr": key = Leader + "attack_trail_01"; break;
                case "enemy_1280_sgmag": key = "enemy_sgmag_attack_trail"; break;
                case "enemy_1283_sgkill": key = "enemy_sgkill_attack_01_trail"; break;
                default: return false;
            }
            var pos = new Vector3(_laneOriginX + shot.X, _laneBaseY + shot.VisualYOffset, 0);
            // Offset only the rendered start. Follow the existing simulation all the way to impact.
            var offset = Vector3.zero;
            if (_unitViews.TryGetValue(shot.SourceUnitId, out var owner) &&
                owner.Visual is ICombatVisual visual && visual.TryGetAnchor(Muzzle(shot.SourceDefinitionId), out var muzzle))
            {
                offset = muzzle - new Vector3(_laneOriginX + shot.StartX, _laneBaseY + shot.StartYOffset, 0);
                offset.x = Mathf.Clamp(offset.x * shot.Direction, -.2f,
                    Mathf.Abs(shot.TargetX - shot.StartX) * .72f) * shot.Direction;
                offset.z = 0;
            }
            pos += offset * (1f - shot.FlightProgress);
            root.transform.position = pos;
            var fx = CreateFx(key, root.transform, pos, shot.IsExecution ? 1.75f : 1.16f, 1);
            if (fx == null) return false;
            if (shot.SourceDefinitionId == "enemy_1290_duflm" && _igniterBolt != null)
            {
                var body = new GameObject("Body") { layer = BattleVfxLayer };
                body.transform.SetParent(fx.transform, false);
                var bolt = body.AddComponent<SpriteRenderer>();
                bolt.sprite = _igniterBolt;
                bolt.sortingOrder = 484;
            }
            entry = new ProjectileViewEntry { Root = root, VisualTransform = fx.transform, FollowsFlightAngle = true, BowOffset = offset };
            return true;
        }

        private void RitualTrail(ref GameObject trail, BattleUnitState u, UnitViewEntry e, Vector3 hand, int targetId)
        {
            const float flight = .24f;
            float remaining = u.WindupSeconds - u.PhaseTimer;
            bool offering = u.Mode == AttackMode.Sacrifice;
            if (u.Phase != UnitActionPhase.Windup || (!offering && u.Mode != AttackMode.Dominion) ||
                remaining > flight || !_unitViews.TryGetValue(targetId, out var target) || target.IsDying)
            {
                if (trail != null) SafeDestroy(trail);
                trail = null;
                return;
            }
            Vector3 body = target.LastWorldPos + Vector3.up * .96f;
            Vector3 start = offering ? body : hand;
            Vector3 end = offering ? hand : body;
            if (trail == null)
                trail = CreateFx(Leader + (offering ? "skill_02_trail_01" : "skill_01_trail_01"),
                    e.Visual.RootObject.transform, start, 1.18f, 1);
            if (trail == null) return;
            trail.transform.position = Vector3.Lerp(start, end, 1f - remaining / flight);
            trail.transform.rotation = Quaternion.Euler(0, 0, Mathf.Atan2(end.y - start.y, end.x - start.x) * Mathf.Rad2Deg);
        }

        private void FollowTerraBone(ref GameObject effect, UnitViewEntry entry, bool active, string key,
            string bone, float scale, int dir, bool rotate = true)
        {
            Vector3 anchor = default;
            float angle = 0;
            bool visible = active && entry.Visual is ITerraMount visual && visual.TryGetMount(bone, out anchor, out angle);
            LoopFx(ref effect, entry, visible, key, 0, scale, dir);
            if (effect != null)
                effect.transform.SetPositionAndRotation(anchor, Quaternion.Euler(0, dir < 0 ? 180 : 0, rotate ? angle : 0));
        }

        private void SyncCleaner(UnitViewEntry entry, BattleUnitState unit, bool alive)
        {
            // Graphic scale .26, HitPoint height 1.6, Special0 follows F_Heads.
            // The template enemy_sgkill_passive upgrades the normal eye while
            // vgctrl_s[aura] is active. The upgrade already includes the base mesh.
            float scale = entry.VisualScale / .26f;
            int dir = unit.ForwardDirection;
            LoopFx(ref entry.StealthFx, entry, alive && unit.Hidden, "enemy_sgkill_buff",
                entry.VisualScale * 1.6f, scale, dir);
            bool upgraded = unit.Executing && _bossFx.ContainsKey("enemy_sgkill_eye_02");
            FollowTerraBone(ref entry.BuffFx, entry, alive && !upgraded, "enemy_sgkill_eye_01",
                "F_Heads", scale, dir);
            bool starting = entry.AuraFx == null;
            FollowTerraBone(ref entry.AuraFx, entry, alive && upgraded, "enemy_sgkill_eye_02",
                "F_Heads", scale, dir);
            if (starting && entry.AuraFx != null)
            {
                // The streak sits under Plane01 (scale .01992). Its source uses
                // Local scaling, so the eye mesh must not also shrink the particles.
                foreach (var ps in entry.AuraFx.GetComponentsInChildren<ParticleSystem>(true))
                {
                    if (ps.name != "Particle System") continue;
                    var main = ps.main;
                    main.scalingMode = ParticleSystemScalingMode.Local;
                    ps.transform.localScale = Vector3.one * scale;
                }
            }
        }

        // enemy_ncrmcr_die_01 dispatches four effects together. The unit may
        // leave the simulation while the Spine animation still moves these bones.
        private void SyncLeaderExit(UnitViewEntry e)
        {
            float scale = e.VisualScale / .27f;
            int dir = e.LeaderExitDirection;
            FollowTerraBone(ref e.EyeFx, e, e.DeathElapsed <= 3f,
                Leader + "c2_buff_eye_end_01", "F_L_Eye_1", scale, dir, false);
            FollowTerraBone(ref e.TailFx, e, e.DeathElapsed <= 40f / 30f,
                Leader + "c2_buff_tail_end_01", "F_Tail_A", scale, dir, false);
            FollowTerraBone(ref e.WaistFx, e, e.DeathElapsed <= 26f / 30f,
                Leader + "c2_buff_waist_end_01", "F_Waist_01", scale * .62f, dir, false);
            FollowTerraBone(ref e.WeaponFx, e, e.DeathElapsed <= 85f / 30f,
                Leader + "c2_buff_weapon_end_01", "C_Weapon_01", scale, dir);
        }

        private void SyncLeader(UnitViewEntry e, BattleUnitState u, bool alive, Vector3 weapon)
        {
            int dir = u.ForwardDirection;
            var feet = e.LastWorldPos;
            float scale = e.VisualScale / .27f;
            bool marked = alive && u.Kindled;
            bool attacking = alive && u.Phase != UnitActionPhase.Move;
            bool starting = attacking && u.AttackCycleId != e.LastAttackCycle;
            bool winding = attacking && u.Phase == UnitActionPhase.Windup;
            float time = winding ? u.PhaseTimer : u.WindupSeconds + u.PhaseTimer;

            RitualTrail(ref e.CastTrail, u, e, weapon, u.LockedTargetUnitId);
            RitualTrail(ref e.OfferingTrail, u, e, weapon, u.SecondRitualTargetId);
            if (alive && e.AuraFx != null && u.CurrentShield <= 0)
                Flash(Leader + "skill_02_shield_end_01", feet, 1.1f, 2.14f, dir);
            LoopFx(ref e.AuraFx, e, alive && u.CurrentShield > 0, Leader + "skill_02_shield_01", 0, 2.14f, dir);

            // Only Special0 (the spear) inherits bone rotation. The eye, waist,
            // tail and fingertip use position followers on the source prefab.
            FollowTerraBone(ref e.EyeFx, e, marked, Leader + "c2_buff_eye_01", "F_L_Eye_1", scale, dir, false);
            FollowTerraBone(ref e.TailFx, e, marked, Leader + "c2_buff_tail_01", "F_Tail_A", scale, dir, false);
            FollowTerraBone(ref e.WaistFx, e, marked, Leader + "c2_buff_waist_01", "F_Waist_01", scale * .62f, dir, false);
            FollowTerraBone(ref e.WeaponFx, e, marked && (u.Mode != AttackMode.Kindle || time >= .8f),
                Leader + "c2_buff_weapon_01", "C_Weapon_01", scale, dir);
            bool ignite = winding && u.Mode == AttackMode.Kindle;
            FollowTerraBone(ref e.FingerFx, e, ignite && time >= .38f, Leader + "skill_03_start_finger_01",
                "F_R_Hand_01", 1.42f, dir, false);
            FollowTerraBone(ref e.FingerGlowFx, e, ignite, Leader + "skill_03_start_finger_02",
                "F_R_Hand_01", 1.42f, dir, false);
            bool spear = attacking && u.Mode == AttackMode.LeaderMelee;
            if (starting && e.SpearFx != null) { SafeDestroy(e.SpearFx); e.SpearFx = null; }
            FollowTerraBone(ref e.SpearFx, e, spear && time < (marked ? 1.8f : 1.4f),
                Leader + (marked ? "attack_start_03_02" : "attack_start_02_02"), "C_Weapon_01", scale, dir);
            if (starting && (u.Mode == AttackMode.Dominion || u.Mode == AttackMode.Kindle))
                Flash(Leader + (ignite ? "skill_03_start_01" : "skill_01_start_01"), feet, 1.45f, ignite ? 1.7f : scale * .88f, dir, e);
            if (!attacking || e.ReleaseCycle == u.AttackCycleId) return;
            if (spear && !marked && time >= .9f)
                Flash(Leader + "attack_start_02_01", feet, .86f, 1.85f, dir, e);
            else if (u.Mode == AttackMode.Normal && !winding)
                Flash(Leader + "attack_start_01", feet, .75f, scale * .88f, dir, e);
            else return;
            e.ReleaseCycle = u.AttackCycleId;
        }

        // Keep the wolf's constant coat of smoke above its body but behind the
        // cleaner's mask. Actual claw strikes and impact sparks remain in front.
        private static void LayerWolfBody(GameObject fx)
        {
            if (fx == null) return;
            foreach (var r in fx.GetComponentsInChildren<Renderer>(true))
                r.sortingOrder = 406 + Mathf.Clamp(r.sortingOrder - 445, 0, 7);
        }

        private static void PrepareMenace(UnitViewEntry e, float radius)
        {
            // The source ring and shadow are flat XY meshes. Keep the outer edge
            // at combat range, even during the initial ripple inside the ring.
            var tint = new MaterialPropertyBlock();
            foreach (var mesh in e.AuraFx.GetComponentsInChildren<MeshRenderer>())
            {
                tint.Clear();
                if (mesh.name == "an")
                {
                    mesh.sortingOrder = 214;
                    mesh.transform.localScale = new Vector3(2.96f, 2.8f, 1f);
                    tint.SetVector("_TintColor", new Vector4(.14f, .025f, .045f, .42f));
                    mesh.SetPropertyBlock(tint);
                }
                else if (mesh.name == "huan")
                {
                    float nativeRadius = mesh.GetComponent<MeshFilter>().sharedMesh.bounds.extents.x * mesh.transform.localScale.x;
                    e.AuraFx.transform.localScale = new Vector3(radius / nativeRadius, .56f, 1f);
                    mesh.sortingOrder = 215;
                    tint.SetVector("_MainColor", new Vector4(.07f, .024f, .028f, .96f));
                    tint.SetFloat("_Amount", .015f);
                    tint.SetFloat("_BorderWidth", .28f);
                    mesh.SetPropertyBlock(tint);

                    // Reuse huan's mesh, flow maps and shared material, with an
                    // independent drift on the inner edge. Both die with the aura.
                    var inner = Instantiate(mesh, mesh.transform, false);
                    inner.name = "MenaceRipple";
                    inner.sortingOrder = 216;
                    tint.SetVector("_MainColor", new Vector4(.47f, .028f, .025f, .84f));
                    tint.SetVector("_UVTween", new Vector4(-.25f, .62f, .07f, 0));
                    inner.SetPropertyBlock(tint);
                    e.MenaceRipple = inner.transform;
                    e.MenaceAge = 0f;
                }
            }
        }

        private void SyncWolf(UnitViewEntry e, BattleUnitState u, bool alive, float dt)
        {
            int dir = u.ForwardDirection;
            var feet = e.LastWorldPos;
            float scale = e.VisualScale / .30f;
            // The source B_buff_01 is itself a dispatcher. Its five children
            // live for the same duration and use different attachment points.
            bool newBody = e.BuffFx == null;
            FollowTerraBone(ref e.LeftPawFx, e, alive, Wolf + "b_buff_01", "B_L_Hand", scale, dir);
            FollowTerraBone(ref e.RightPawFx, e, alive, Wolf + "b_buff_01_02", "B_R_Hand", scale, dir);
            FollowTerraBone(ref e.ForearmFx, e, alive, Wolf + "b_buff_01_03", "B_L_Forearm", scale, dir);
            FollowTerraBone(ref e.ChestFx, e, alive, Wolf + "b_buff_01_04", "B_Chest", scale, dir);
            FollowTerraBone(ref e.EyeFx, e, alive, Wolf + "b_buff_03", "A_Eye", scale, dir, false);
            LoopFx(ref e.BuffFx, e, alive, Wolf + "b_buff_01_05", 0f, 1.65f, dir);
            if (newBody && e.BuffFx != null)
            {
                LayerWolfBody(e.LeftPawFx);
                LayerWolfBody(e.RightPawFx);
                LayerWolfBody(e.ForearmFx);
                LayerWolfBody(e.ChestFx);
                LayerWolfBody(e.EyeFx);
                LayerWolfBody(e.BuffFx);
            }
            bool newRing = e.AuraFx == null;
            LoopFx(ref e.AuraFx, e, alive && u.Menacing, Wolf + "b_buff_02", .04f, 1f, dir);
            if (newRing && e.AuraFx != null) PrepareMenace(e, u.MenaceRadius);
            const float rise = .38f;
            if (e.AuraFx != null && e.MenaceRipple != null && e.MenaceAge < rise)
            {
                e.MenaceAge += dt;
                float size = Mathf.SmoothStep(.32f, .92f, e.MenaceAge / rise);
                e.MenaceRipple.localScale = new Vector3(size, size, 1f);
            }
            if (!alive || u.Phase == UnitActionPhase.Move || u.Sealed || u.Stun > 0) return;
            bool howl = u.Mode == AttackMode.Terror;
            float time = u.Phase == UnitActionPhase.Windup ? u.PhaseTimer : u.WindupSeconds + u.PhaseTimer;
            Vector3 origin = feet + (howl ? new Vector3(.86f * dir, 1.27f) : new Vector3(.68f * dir, .54f));
            // The howl starts with B_Skill_Begin (5 frames), then B_Skill_Loop
            // emits preset indices 0 and 1 at its frames 0 and 20 respectively.
            if (time >= (howl ? 5f / 30 : .5f) && e.WolfSwipeCycle != u.AttackCycleId)
            {
                e.WolfSwipeCycle = u.AttackCycleId;
                Flash(Wolf + (howl ? "b_skill_loop_start_02" : "b_attack_01_start"), origin, .85f,
                    howl ? 1.02f : 1.32f, dir, e);
            }
            if (time >= (howl ? 25f / 30 : .8f) && e.WolfFollowCycle != u.AttackCycleId)
            {
                e.WolfFollowCycle = u.AttackCycleId;
                Flash(Wolf + (howl ? "b_skill_loop_start" : "b_attack_01_start_02"), origin, .88f,
                    howl ? 1.12f : 1.25f, dir, e);
            }
        }

        private void SyncFlameTroop(UnitViewEntry e, BattleUnitState u, bool alive)
        {
            bool guard = u.Ability == UnitAbility.FlameGuard;
            int dir = u.ForwardDirection;
            string prefix = guard ? "enemy_duskld_" : "enemy_duskls_";
            float scale = e.VisualScale / .27f;
            bool ember = u.IsAlive && u.IsEmber;
            FollowTerraBone(ref e.AuraFx, e, ember && !u.EmberRising, prefix + "idle_2",
                guard ? "C_wow" : "C_What", scale * (guard ? .49f : .56f), dir);
            if (guard)
            {
                LoopFx(ref e.BuffFx, e, alive && u.NearFlame, prefix + "shield", 0, scale, dir);
                bool attacking = alive && u.Phase != UnitActionPhase.Move;
                float time = u.Phase == UnitActionPhase.Windup ? u.PhaseTimer : u.WindupSeconds + u.PhaseTimer;
                FollowTerraBone(ref e.SpearFx, e, attacking && time < 1.4f,
                    prefix + "attack_start_02", "F_Weapon", scale, dir);
            }
            else
            {
                FollowTerraBone(ref e.BuffFx, e, alive && u.NearFlame,
                    prefix + "weapon_buff", "C_Weapon", scale, dir);
                if (ember && !e.Ember) Flash(prefix + "revive_2", e.LastWorldPos, 1f, scale, dir, e);
            }
            e.Ember = ember;
            // RebornToDefault has two simultaneous layers. Start both with the
            // Revive animation, and let the owner cancel them when ash is extinguished.
            if (u.EmberRising && !e.EmberRising)
            {
                Flash(prefix + (guard ? "revive_1" : "revive_3"), e.LastWorldPos, 1.05f, scale, dir, e);
                Flash(prefix + (guard ? "revive_2" : "revive_4"), e.LastWorldPos, .85f, scale, dir, e);
            }
            e.EmberRising = u.EmberRising;
        }

        private void SyncCasterRelease(UnitViewEntry e, BattleUnitState u, Vector3 hand)
        {
            if (u.Phase == UnitActionPhase.Move || e.ReleaseCycle == u.AttackCycleId) return;
            bool igniter = u.Ability == UnitAbility.Igniter;
            int dir = u.ForwardDirection;
            float scale = e.VisualScale / .27f * .82f;
            // Root-space prefabs already contain local emitter offsets. Center
            // their flashes on the actual Spine muzzle without adding that offset twice.
            if (igniter && e.LastAttackCycle != u.AttackCycleId)
                Flash(Igniter + "attack_start", hand - new Vector3(.252f * dir, .513f) * scale, .7f, scale, dir, e);
            float delay = igniter ? .6f : .4f;
            if (u.Phase == UnitActionPhase.Windup && u.PhaseTimer < delay) return;
            Vector3 center = igniter ? new Vector3(.269f * dir, .47f) : new Vector3(.352f * dir, .588f);
            Flash(igniter ? Igniter + "attack_01" : "enemy_sgmag_attack_start",
                hand - center * scale, .78f, scale, dir, e);
            e.ReleaseCycle = u.AttackCycleId;
        }

        private void SyncTerraEffects(UnitViewEntry e, BattleUnitState u, float dt)
        {
            if (u.Ability < UnitAbility.FlameSoldier) return;
            e.NativeExit = true;
            bool alive = u.CanFight && !u.IsEmber;
            if (e.GroundShadow != null && (u.Ability == UnitAbility.FlameGuard || u.Ability == UnitAbility.FlameSoldier))
                e.GroundShadow.enabled = !u.IsEmber && !e.DeathComplete;
            var feet = e.LastWorldPos;
            int dir = u.ForwardDirection;
            var weapon = feet + new Vector3(dir * .45f, 1.18f, 0);
            string muzzle = Muzzle(u.Definition.unitId);
            if (muzzle != null && e.Visual is ICombatVisual combat && combat.TryGetAnchor(muzzle, out var hand))
                weapon = hand;
            LoopFx(ref e.SealFx, e, alive && u.Sealed, Leader + "skill_01_buff_01", e.IsBoss ? 1.32f : .93f,
                e.IsBoss ? 2.14f : 1.8f);
            LoopFx(ref e.TerrorFx, e, alive && u.Frightened, Wolf + "a_skill_end_buff", 0, e.IsBoss ? 1.96f : 1.52f);
            LoopFx(ref e.MenaceFx, e, alive && u.MenaceSlow > 0 && !u.Frightened,
                Wolf + "b_buff_02_02", 0, e.IsBoss ? 1.86f : 1.38f);
            bool recovering = alive && u.Recovery > 0;
            if (recovering && e.ScorchSize <= 0f) e.ScorchSize = ScorchSpan(e);
            LoopFx(ref e.BurnFx, e, recovering, "common_firedamage_debuff",
                e.ScorchSize * .15f, e.ScorchSize * .65f);
            if (e.HpFrame != null) SyncGauge(e, u);
            if (u.Ability == UnitAbility.FlameGuard || u.Ability == UnitAbility.FlameSoldier)
                SyncFlameTroop(e, u, alive);
            if (alive && (u.Ability == UnitAbility.Igniter || u.Ability == UnitAbility.FamilyCaster))
                SyncCasterRelease(e, u, weapon);
            if (u.Ability == UnitAbility.Eblana && !e.IsDying) SyncLeader(e, u, alive, weapon);
            if (u.Ability == UnitAbility.Igniter)
                LoopFx(ref e.BuffFx, e, alive && u.MarkedForNewLife, Leader + "buff_01", .08f, 1.28f, dir);
            if (u.IsCleaner) SyncCleaner(e, u, alive);
            if (u.Ability == UnitAbility.FamilyCar) LoopFx(ref e.AuraFx, e, alive, "enemy_sgcar_light", .55f, 1.1f, dir);
            if (u.Ability == UnitAbility.Zaaro) SyncWolf(e, u, alive, dt);
            if (!u.IsAlive && !e.IsDying)
            {
                if (u.Ability == UnitAbility.FamilyCar && !u.CarEngaged) Flash("enemy_sgcar_die_1", feet, 1.3f, 1.2f, dir);
                if (u.Ability == UnitAbility.FamilySoldier) Flash("enemy_sgman_die_01", feet, .9f, 1f, dir);
                if (u.Ability == UnitAbility.Eblana)
                {
                    if (u.Kindled) e.LeaderExitDirection = dir;
                    Flash(Leader + "die_01", feet, 1.6f, 1.45f, dir);
                }
            }
            if (!alive || u.AttackCycleId == e.LastAttackCycle || u.Phase == UnitActionPhase.Move) return;
            string start = null;
            switch (u.Ability)
            {
                case UnitAbility.FlameSoldier:
                case UnitAbility.FlameGuard:
                    // Retain the full blade attachment; keep the wide sweep
                    // between the common floor and the health plates.
                    Flash(u.Ability == UnitAbility.FlameGuard ? "enemy_duskld_attack_start_01" : "enemy_duskls_attack_start",
                        feet + new Vector3(.21f * dir, .78f), 1.36f, e.VisualScale / .27f * .61f, dir, e);
                    break;
                case UnitAbility.FamilyCar: start = "enemy_sgcar_attack"; break;
                case UnitAbility.Cleaner:
                    // spark already sits at (.453, .74) in the original prefab.
                    Flash("enemy_sgkill_attack_01_start", feet, .75f, e.VisualScale / .26f, dir, e);
                    break;
                case UnitAbility.Zaaro:
                    if (u.Mode == AttackMode.Terror)
                        Flash(Wolf + "a_skill_end_start_02", feet + Vector3.up * 1.6f, .9f, 1.3f, dir, e, "A_Eye");
                    if (u.Mode == AttackMode.Terror) start = Wolf + "a_skill_end_start";
                    break;
            }
            if (start != null) Flash(start, weapon, 1.1f, e.IsBoss ? 1.15f : 1f, dir, e, muzzle);
        }
    }
}
