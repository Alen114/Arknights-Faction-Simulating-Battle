using System.Collections.Generic;
using ArknightsPlinko.Battle;
using ArknightsPlinko.Core;
using ArknightsPlinko.Data;
using UnityEngine;

namespace ArknightsPlinko.Visual
{
    public sealed partial class BattleScenePresenter
    {
        private const string MaritusFx = "enemy_dsbish_";
        public const float MaritusAltitude = .54f;
        private const string MaritusMount = "C_Clothes_4"; // Native SpecialPoint0
        private const int RibbonSegments = 18;
        private const string HalberdFx = "enemy_sfji_";
        private const string LampFx = "enemy_sfden_";
        private const string Paperweight = "enemy_1201_sfzhi_2";
        private const string Gatherer = "enemy_1436_dsdivi_2";
        private Material _maritusRibbon, _evolutionSign;
        private MaterialPropertyBlock _lampTint;
        private static readonly string[] PalsyMarks = { null, "common_061_numb_01", "common_061_numb_02", "common_061_numb_03" };

        private void LoadEpisodeThreeEffects()
        {
            var meterShader = Resources.Load<Shader>("CombatMeter");
            if (meterShader != null && meterShader.isSupported)
            {
                _unitMeterMaterial = new Material(meterShader);
                _unitMeterMaterial.SetFloat("_Padding", MeterPadding);
                _ownedMaterials.Add(_unitMeterMaterial);
                _meterState = new MaterialPropertyBlock();
            }
            foreach (var prefab in Resources.LoadAll<GameObject>("EP03FX")) _bossFx[prefab.name] = prefab;
            if (_epMaterial == null) LoadScorchGauge();
            if (_bossFx.TryGetValue(MaritusFx + "c1_line_01", out var link))
            {
                var line = link.GetComponentInChildren<LineRenderer>(true);
                if (line == null) return;
                _maritusRibbon = new Material(line.sharedMaterial);
                _maritusRibbon.SetFloat("_SeaLink", 1f);
                _maritusRibbon.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                _ownedMaterials.Add(_maritusRibbon);
            }
        }

        private bool EpisodeThreeHit(string id, HitEffectKind kind, Vector3 at, int dir)
        {
            // The explosion/burst event is emitted once even when several victims share it.
            if (kind == HitEffectKind.NeuralBurst || kind == HitEffectKind.RelicImpact) return true;
            switch (id)
            {
                case Paperweight:
                case Gatherer: return true;
                case "enemy_1195_sfyin_2": return !FirstImpact(1, at) || Flash("common_enemy_hit_01", at, .38f, 1.24f, dir);
                case "enemy_1209_sfden_2": return !FirstImpact(2, at) || Flash(LampFx + "attack_hit_01", at, .64f, 1.12f, dir);
                case "enemy_1207_sfji_2":
                    return !FirstImpact(kind == HitEffectKind.BladeStrike ? 3 : 4, at) || Flash(kind == HitEffectKind.BladeStrike ? HalberdFx + "02_attack_02_hit_02" :
                        HalberdFx + "attack_01_hit_01", at, .81f, 1.4f, dir);
                case "enemy_1433_dsbasi_2": return !FirstImpact(5, at) || Flash("enemy_dsbasi_attack_hit", at, .48f, 1.08f, dir);
                case "enemy_1437_dsfull_2": return !FirstImpact(6, at) || Flash("enemy_dsfull_attack_hit", at, .72f, 1.3f, dir);
                default: return false;
            }
        }

        private bool EpisodeThreeDetonation(ProjectileDetonatedEvent evt, Vector3 at)
        {
            if (evt.SourceDefinitionId == Paperweight)
                return !FirstImpact(7, at) || Flash("enemy_sfzhi_attack_hit_01", at, .72f, .92f);
            return evt.SourceDefinitionId == Gatherer && (!FirstImpact(8, at) || Flash("enemy_dsdivi_attack_hit", at, .85f, .96f));
        }

        private bool EpisodeThreeTrail(ProjectileState shot, GameObject root, out ProjectileViewEntry entry)
        {
            entry = null;
            bool ink = shot.SourceDefinitionId == Paperweight;
            if (!ink && shot.SourceDefinitionId != Gatherer) return false;
            var start = new Vector3(_laneOriginX + shot.StartX, _laneBaseY + shot.StartYOffset);
            var origin = start;
            if (_unitViews.TryGetValue(shot.SourceUnitId, out var owner) &&
                owner.Visual is ICombatVisual combat && combat.TryGetAnchor("Muzzle", out var muzzle))
                origin = muzzle;
            root.transform.position = origin;
            if (!ink && FirstImpact(9, origin)) Flash("enemy_dsdivi_attack_start_02", origin, .52f, .94f, shot.Direction);
            if (shot.CarriesNeuralDamage) LightNeuralProjectile(root.transform);
            var trail = CreateFx(ink ? "enemy_sfzhi_trail_01" : "enemy_dsdivi_attack_trail",
                root.transform, origin, ink ? 1.38f : 1.21f, 1);
            if (trail == null) return false;
            // The shot keeps the simulation's original arc, duration and fixed ground impact point.
            entry = new ProjectileViewEntry { Root = root, VisualTransform = trail.transform,
                FollowsFlightAngle = true, BowOffset = origin - start };
            return true;
        }

        private void OnEpisodeThreeEvent(EpisodeThreeEvent evt)
        {
            var feet = new Vector3(_laneOriginX + evt.X + UnitDisplayShift(evt.UnitId), _laneBaseY + evt.Y);
            int dir = evt.Side == FactionSide.Left ? 1 : -1;
            _unitViews.TryGetValue(evt.UnitId, out var entry);
            float fit = entry?.AttachmentScale ?? 1f;
            // The simulation publishes one event per recipient. Their individual
            // signs are bound in SyncEpisodeThree, but the caster acts only once.
            if (evt.Cue == EpisodeThreeCue.Evolve && entry != null)
            {
                if (entry.EvolutionCast) return;
                entry.EvolutionCast = true;
            }
            if (entry?.Visual is IEpisodeThreeVisual visual) visual.PlayAction(evt.Cue);
            switch (evt.Cue)
            {
                case EpisodeThreeCue.NeuralWave:
                    ShowNeuralWave(NeuralOrigin(entry, feet, fit));
                    break;
                case EpisodeThreeCue.RelicImpact:
                    Flash("enemy_sfzhi_attack_hit_01", feet + Vector3.up * (.55f * fit), .68f, 1.28f * fit, dir);
                    break;
                case EpisodeThreeCue.Conceal:
                    ShowLampRange(feet, _sim.ConcealRadius(evt.Side));
                    break;
                case EpisodeThreeCue.Division:
                case EpisodeThreeCue.Stress:
                    if (FirstImpact(10, feet)) Flash(MaritusFx + "call_birth", feet, .94f, .89f * fit, dir);
                    break;
                case EpisodeThreeCue.Release:
                    Flash("enemy_dsfull_buff_03", feet + Vector3.up * (.46f * fit), .82f, .94f * fit, dir);
                    break;
                case EpisodeThreeCue.Summon:
                    MaritusCast("call", feet + Vector3.up * MaritusAltitude, 1.32f, 1.55f * fit, dir, entry);
                    Flash(MaritusFx + "call_birth", feet, 1.12f, 1.35f, dir);
                    break;
                case EpisodeThreeCue.Evolve:
                    MaritusCast("c1_start_01", feet + Vector3.up * (MaritusAltitude + .41f * fit), 1.97f, 1.74f * fit, dir, entry);
                    break;
                case EpisodeThreeCue.Link:
                    if (entry != null) entry.Metamorphosis = 0;
                    break;
                case EpisodeThreeCue.Empower:
                    MaritusCast("c2_skill02_start_01", feet + Vector3.up * (MaritusAltitude + .41f * fit), 1.98f, 1.72f * fit, dir, entry);
                    MaritusGroundPulse(feet);
                    break;
                case EpisodeThreeCue.NeuralBurst:
                    Flash("common_nerve_injury_01_hit", feet + Vector3.up * (entry?.IsBoss == true ? 1.38f : .85f) * fit,
                        1.02f, (entry?.IsBoss == true ? 1.76f : 1.3f) * fit);
                    break;
                case EpisodeThreeCue.Paralysis:
                    // The victim has already paid one stack. Discharge at the body,
                    // independently of its remaining overhead lightning symbol.
                    Flash("common_061_numb_hit_01", feet + Vector3.up * (entry?.IsBoss == true ? 1.26f : .85f) * fit,
                        .64f, (entry?.IsBoss == true ? 1.43f : 1.13f) * fit, dir, entry);
                    break;
            }
        }

        private void ShowLampRange(Vector3 feet, float radius)
        {
            // InvisibleShield creates this field at cast position. Only the recipient
            // status follows a moving unit. The ground mesh spans 1.12 x 4.2 units.
            // Configure the local instance before the native t=0 burst fires.
            const string key = LampFx + "skill_range_01";
            if (!_bossFx.TryGetValue(key, out var source)) return;
            if (_lampTint == null) _lampTint = new MaterialPropertyBlock();
            var field = Instantiate(source, transform, false);
            field.name = key;
            field.transform.position = feet + Vector3.up * .06f;
            field.transform.localScale = new Vector3(radius / 2.35f, .34f, .34f);
            int overlaps = 0;
            foreach (var other in _bursts)
                if (other.Root != null && other.Root.name == key &&
                    Mathf.Abs(other.Root.transform.position.x - feet.x) < radius) ++overlaps;
            foreach (var layer in field.GetComponentsInChildren<Renderer>(true))
            {
                layer.sortingOrder = 310;
                if (layer.name != "smoke_01 (2)" || !layer.TryGetComponent<ParticleSystem>(out var ink)) continue;
                // Keep the 15 original flipbook particles, dissolve and lifetime
                // curves. Spread their source along the lane behind the feet.
                layer.sortingOrder = 319;
                ink.transform.localPosition = new Vector3(0f, 1.43f, -.05f);
                var main = ink.main;
                main.simulationSpace = ParticleSystemSimulationSpace.Local;
                main.startSpeed = 0;
                main.startSizeMultiplier *= 1.26f;
                main.startLifetime = new ParticleSystem.MinMaxCurve(2.5f, 3f);
                var shape = ink.shape;
                shape.shapeType = ParticleSystemShapeType.Box;
                shape.scale = new Vector3(3.65f, .49f, .01f);
                layer.GetPropertyBlock(_lampTint);
                _lampTint.SetColor("_TintColor", new Color(.045f, .04f, .055f, 1.33f / (1 + overlaps)));
                layer.SetPropertyBlock(_lampTint);
                var motion = field.GetComponent<BossFxMotion>();
                if (motion == null) continue;
                int at = motion.tracks.Length;
                System.Array.Resize(ref motion.tracks, at + 1);
                motion.tracks[at] = new BossFxMotion.Track { node = ink.transform, property = "localScale",
                    duration = .44f, samples = new[] { new Vector4(.22f, 1.4f, 1, 0),
                        new Vector4(.69f, 2.4f, 1, 0), new Vector4(.93f, 2.65f, 1, 0), new Vector4(1, 2.85f, 1, 0) } };
            }
            field.SetActive(true);
            _bursts.Add(new Burst { Root = field, Remaining = 3f });
        }

        private void SyncLampConcealment(UnitViewEntry entry, BattleUnitState unit)
        {
            // enemy_sfden_invisible[real] binds common_invisible. Only adapt
            // this instance. The other episodes still use the shared original.
            var effect = entry.StealthFx;
            if (effect == null || unit.ConcealRemaining <= 0f) return;
            if (effect != entry.LampConcealFx)
            {
                entry.LampConcealFx = effect;
                effect.transform.localScale = Vector3.one * (unit.IsRelic ? .72f * entry.AttachmentScale : entry.VisualScale * 3f);
                foreach (var layer in effect.GetComponentsInChildren<Renderer>(true))
                {
                    layer.sortingOrder = layer.name == "diandian" ? 424 : 321;
                    if (layer.name != "yanwu" || !layer.TryGetComponent<ParticleSystem>(out var smoke)) continue;
                    entry.LampSmoke = layer;
                    layer.sortingOrder = 420;
                    layer.transform.localPosition = Vector3.up * .34f;
                    var main = smoke.main;
                    main.simulationSpace = ParticleSystemSimulationSpace.Local;
                    main.startSizeMultiplier *= .78f;
                }
            }
            if (entry.LampSmoke == null) return;
            if (_lampTint == null) _lampTint = new MaterialPropertyBlock();
            // Avoid a solid black wall when a pile of relics leaves one body.
            int nearby = 0;
            var units = _sim.Units;
            for (int i = 0; i < units.Count; ++i)
                if (units[i].Side == unit.Side && units[i].Hidden && units[i].IsAlive &&
                    Mathf.Abs(units[i].X - unit.X) < .84f) ++nearby;
            float alpha = Mathf.Clamp01(unit.ConcealRemaining / .26f) / Mathf.Max(1, nearby);
            entry.LampSmoke.GetPropertyBlock(_lampTint);
            _lampTint.SetColor("_TintColor", new Color(.085f, .077f, .1f, 1.14f * alpha));
            entry.LampSmoke.SetPropertyBlock(_lampTint);
        }

        private static string RelicParticle(string id)
        {
            switch (id)
            {
                case "enemy_1196_msfyin_2": return "enemy_msfyin_idle_02";
                case "enemy_1202_msfzhi_2": return "enemy_msfzhi_idle_02";
                case "enemy_1210_msfden_2": return "enemy_msfden_idle_02";
                case "enemy_1208_msfji_2": return "enemy_msfji_idle_02";
                default: return null;
            }
        }

        private void SyncEpisodeThree(UnitViewEntry entry, BattleUnitState u, float dt)
        {
            if (u.NeuralLimit > 0f)
            {
                if (entry.HpFill != null) SyncGauge(entry, u, true);
                // The overflow glyph emits once for .4s. Use the three genuine
                // looping symbols so the remaining charge survives long marches.
                string symbol = PalsyMarks[u.CanFight ? Mathf.Clamp(u.ParalysisStacks, 0, 3) : 0];
                if (entry.Numb != null && entry.Numb.name != symbol)
                    LoopFx(ref entry.Numb, entry, false, entry.Numb.name);
                if (symbol != null && entry.Numb == null)
                {
                    LoopFx(ref entry.Numb, entry, true, symbol, entry.BarY, 1.46f);
                    if (entry.Numb != null)
                        foreach (var layer in entry.Numb.GetComponentsInChildren<Renderer>(true)) layer.sortingOrder = 505;
                }
                if (entry.Numb != null)
                    entry.Numb.transform.localPosition = new Vector3(entry.HpFill != null ? entry.BarWidth * .5f + .26f : 0,
                        entry.HpFill != null ? entry.BarY - .14f : 1.87f * entry.AttachmentScale);
            }
            if (u.Ability < UnitAbility.Mingjian || u.Ability > UnitAbility.Maritus || entry.IsDying) return;
            SyncLampConcealment(entry, u);
            entry.NativeExit = true;
            Vector3 feet = entry.LastWorldPos;
            float fit = entry.AttachmentScale;
            int dir = u.ForwardDirection;
            bool alive = u.IsAlive;
            bool attack = alive && u.AttackCycleId != entry.LastAttackCycle &&
                          (u.Phase == UnitActionPhase.Windup || u.Phase == UnitActionPhase.Cooldown);
            switch (u.Ability)
            {
                case UnitAbility.Mingjian:
                    if (!alive) Flash("enemy_sfjin_die_01", feet, 1f, 1.62f * fit, dir);
                    break;
                case UnitAbility.Xintao:
                    if (!alive) Flash("enemy_sfzhi_die_01", feet, 1f, 1.62f * fit, dir);
                    break;
                case UnitAbility.Tanghuang:
                    LoopFx(ref entry.PrimaryFx, entry, alive, LampFx + "02_buff_01", 1.12f * fit, 1.2f * fit, dir);
                    if (entry.Visual is ICombatVisual lamp)
                    {
                        if (entry.PrimaryFx != null && lamp.TryGetAnchor("F_Fire", out var light))
                            entry.PrimaryFx.transform.position = light;
                        if (attack && lamp.TryGetAnchor("bone4", out var lampOrigin))
                            Flash(LampFx + "attack_start_01", lampOrigin, .87f, 1.31f * fit, dir, entry, "bone4");
                    }
                    if (!alive) Flash(LampFx + "die_01", feet, 1.06f, 1.95f * fit, dir);
                    break;
                case UnitAbility.Xinxing:
                    SyncBrokenBlades(entry, u, attack);
                    break;
                case UnitAbility.Relic:
                    string idle = RelicParticle(u.Definition.unitId);
                    if (idle != null) LoopFx(ref entry.RelicGlow, entry, alive, idle, .38f * fit, 1.33f * fit, dir);
                    break;
                case UnitAbility.Gatherer:
                    if (attack && entry.Visual is ICombatVisual mouth && mouth.TryGetAnchor("Muzzle", out var muzzle))
                        Flash("enemy_dsdivi_attack_start_01", muzzle, .51f, 1.05f * fit, dir, entry, "Muzzle");
                    break;
                case UnitAbility.Breeder:
                    // Reserve a separate native mark for each passenger in this two-way adaptation.
                    LoopFx(ref entry.Passenger, entry, alive, u.BreederChildTier == 2 ?
                        "enemy_dsfull_buff_02" : "enemy_dsfull_buff_04", 0f, 1.64f * fit, 1);
                    if (!alive) Flash("enemy_dsfull_die_01", feet, 1.2f, 1.62f * fit, dir);
                    break;
                case UnitAbility.Maritus:
                    SyncMaritus(entry, u, dt);
                    break;
            }
            if (u.IsSalviaTroop || u.IsMaritus) SyncNeuralLight(entry, u);
            if (!u.IsSalviaTroop) return;
            float size = (u.Ability == UnitAbility.Breeder ? 1.48f : 1.08f) * fit;
            // dsbish_s_2[core] uses this exact pool in the source enemy prefab.
            bool evolved = alive && u.IsEvolved;
            LoopFx(ref entry.Evolution, entry, evolved, MaritusFx + "c1_skill02_buff_01", .11f * fit, size * 1.25f, dir);
            SyncEvolutionMark(entry, u, evolved);
            if (alive && u.MaritusStacks > entry.Empowerment)
                Flash(MaritusFx + "c2_skill01_buff_02", feet, 1.18f, size, dir, entry);
            entry.Empowerment = u.MaritusStacks;
        }

        private void SyncBrokenBlades(UnitViewEntry entry, BattleUnitState u, bool attack)
        {
            if (entry.BrokenBlades == null) entry.BrokenBlades = new GameObject[4];
            var feet = entry.LastWorldPos;
            int dir = u.ForwardDirection;
            int count = u.IsAlive ? u.BladesRemaining : 0;
            float scale = entry.VisualScale * 2.92f;
            for (int i = 0; i < entry.BrokenBlades.Length; ++i)
            {
                if ((entry.BrokenBlades[i] != null) == (i < count)) continue;
                string suffix = (i + 1).ToString();
                if (i >= count && u.IsAlive)
                    Flash(HalberdFx + "02_buff_end_0" + suffix, feet, .56f, scale, dir);
                LoopFx(ref entry.BrokenBlades[i], entry, i < count, HalberdFx + "02_buff_0" + suffix, 0, scale, dir);
            }
            bool windup = u.Phase == UnitActionPhase.Windup;
            bool interrupted = u.PalsyRemaining > 0f || (windup && u.ParalysisStacks > 0);
            bool swinging = u.IsAlive && !interrupted && (windup || u.Phase == UnitActionPhase.Cooldown);
            if (interrupted && entry.HalberdSwingCycle == u.AttackCycleId && entry.HalberdArc != null)
            {
                // Neural damage can arrive during the two pre-contact frames.
                entry.HalberdArc.SetActive(false);
                entry.HalberdArc = null;
            }
            if (attack) entry.HalberdPowered = count > 0;
            // C_Weapon sweeps from 152 to -27 degrees over frames 14-17. The
            // authored seven-frame UV sweep must overlap OnAttack (frame 16).
            float relative = windup ? u.PhaseTimer - u.WindupSeconds : u.PhaseTimer;
            if (swinging && relative >= -2f / 30f && entry.HalberdSwingCycle != u.AttackCycleId)
            {
                entry.HalberdSwingCycle = u.AttackCycleId;
                ShowHalberdArc(entry, dir);
            }
            // Keep the last powered strike attached through its follow-through,
            // even though the simulation already spent the fourth blade at contact.
            bool charging = swinging && entry.HalberdPowered && relative <= .30f;
            LoopFx(ref entry.WeaponFx, entry, charging, HalberdFx + "02_attack_02_weapon_02", .84f,
                entry.VisualScale * 3.08f, dir);
            if (entry.WeaponFx != null && entry.Visual is ITerraMount mount &&
                mount.TryGetMount("C_Weapon", out var position, out float angle))
            {
                entry.WeaponFx.transform.position = position;
                entry.WeaponFx.transform.rotation = Quaternion.Euler(0, dir < 0 ? 180 : 0, angle);
            }
        }

        private void MaritusCast(string suffix, Vector3 world, float seconds, float scale, int dir, UnitViewEntry caster)
        {
            var go = CreateFx(MaritusFx + suffix, transform, world, scale, dir);
            if (go == null) return;
            // The additive silhouette overlaps three simultaneous casts at summon time.
            // Keep the large light planes behind the caster and the spray in front.
            bool loss = suffix == "blood_01";
            foreach (var layer in go.GetComponentsInChildren<Renderer>(true))
            {
                if (layer.name.StartsWith("caihong") || layer.name.StartsWith("flash") ||
                    layer.name.StartsWith("baoshan") || loss && layer.name != "glow_wave")
                    layer.sortingOrder = 396;
                if (loss && layer.name == "glow_wave")
                {
                    var tint = new MaterialPropertyBlock();
                    layer.GetPropertyBlock(tint);
                    tint.SetVector("_TintColor", new Vector4(1, 1, 1, .38f));
                    layer.SetPropertyBlock(tint);
                }
            }
            _bursts.Add(new Burst { Root = go, Remaining = seconds, Owner = caster,
                Offset = caster == null ? Vector3.zero : world - caster.LastWorldPos });
        }

        private void ShowHalberdArc(UnitViewEntry entry, int dir)
        {
            // C_Weapon extends 6.39 local units from the grip. Plane.053 has
            // transparent padding outside the painted edge at radius 1.30.
            const float bladeLength = 6.39f;
            const float inkRadius = 1.30f;
            float arcScale = entry.VisualScale * bladeLength / inkRadius;
            bool powered = entry.HalberdPowered;
            var arc = CreateFx(HalberdFx + (powered ? "02_attack_02_start_02" : "attack_01_start_01"),
                transform, entry.LastWorldPos, arcScale, dir);
            if (arc == null) return;
            entry.HalberdArc = arc;
            // Pivot the authored arc around the mid-swing grip on either side.
            arc.transform.localRotation = Quaternion.Euler(0f, dir < 0 ? 180f : 0f, -18f);
            var grip = new Vector3(.15f * dir, 1.34f, 0f) * entry.VisualScale;
            var offset = grip - arc.transform.TransformVector(new Vector3(.28458f, .84838f, 0f));
            arc.transform.position = entry.LastWorldPos + offset;
            // Both modes share blkswb_23..26. Keep the four-layer cinnabar and
            // three-layer ink/gold palettes separate without changing shared
            // materials or overwriting the native UV animation on those layers.
            var tint = new MaterialPropertyBlock();
            var motion = arc.GetComponent<BossFxMotion>();
            var layers = arc.GetComponentsInChildren<ParticleSystemRenderer>();
            foreach (var layer in layers)
            {
                if (!layer.name.StartsWith("slash_")) continue;
                bool glint = layer.name == "slash_add_01";
                bool edge = layer.name == "slash_edge_01";
                layer.GetPropertyBlock(tint);
                // Plane.053's imported particle vertex RGB darkens the white
                // alpha textures. Supply the source gradient independently and
                // retain the actual particle/mesh alpha, blend modes and motion.
                tint.SetFloat("_HalberdSlash", 1f);
                Vector4 color = powered
                    ? (glint ? new Vector4(1f, .76f, .63f, .9f) : new Vector4(1f, .21f, .21f, 1.42f))
                    : (glint || edge ? new Vector4(.96f, .77f, .28f, 1.38f) : new Vector4(.18f, .21f, .19f, 1.15f));
                tint.SetVector("_TintColor", color);
                layer.SetPropertyBlock(tint);
                if (motion == null || glint || !powered) continue;
                float duration = edge ? .53f : layer.name == "slash_ab_02" ? .50f : .30f;
                var warm = new Vector4(1f, .57f, .57f, color.w);
                var fade = new Vector4(.08f, .08f, .08f, color.w);
                int next = motion.tracks.Length;
                System.Array.Resize(ref motion.tracks, next + 1);
                motion.tracks[next] = new BossFxMotion.Track { target = layer, node = layer.transform,
                    property = "_TintColor", duration = duration, samples = new[] { warm, color, color, fade } };
            }
            _bursts.Add(new Burst { Root = arc, Remaining = powered ? .81f : .45f, Owner = entry, Offset = offset });
        }

        private void SyncMaritus(UnitViewEntry entry, BattleUnitState boss, float dt)
        {
            bool alive = boss.IsAlive;
            int dir = boss.ForwardDirection;
            entry.EvolutionCast = false;
            var origin = entry.LastWorldPos + Vector3.up * MaritusAltitude;
            float fit = entry.AttachmentScale;
            if (alive && entry.Metamorphosis >= 0)
            {
                // The original reborn loop lasts until Revive_End begins to lift the body.
                float before = entry.Metamorphosis;
                float after = before + dt;
                if (before < .38f && after >= .38f)
                {
                    Flash(MaritusFx + "revive_loop", origin + Vector3.up * (.24f * fit), 1.13f, .97f * fit, dir, entry);
                    Flash(MaritusFx + "revive_loop_01", origin + Vector3.up * (.26f * fit), 1.13f, 1.54f * fit, dir, entry);
                }
                if (before < 1.34f && after >= 1.34f)
                    Flash(MaritusFx + "revive_loop_end", origin + Vector3.up * (.24f * fit), 1.59f, 1.27f * fit, dir, entry);
                if (before < 1.92f && after >= 1.92f)
                    Flash(MaritusFx + "c2_skill01_buff_01", origin, 4.58f, 1.37f * fit, dir, entry);
                entry.Metamorphosis = after >= 1.92f ? -1 : after;
            }

            LoopFx(ref entry.AuraFx, entry, alive, MaritusFx + "invincible_01", MaritusAltitude, 1.68f * fit, dir);
            LoopFx(ref entry.PrimaryFx, entry, alive && !boss.MaritusPhaseTwo, MaritusFx + "c1_buff_01",
                MaritusAltitude + 1.45f * fit, 1.72f * fit, dir);
            bool phaseB = alive && boss.MaritusPhaseTwo &&
                (entry.Metamorphosis < 0 || entry.Metamorphosis >= 1.34f);
            if (phaseB && entry.SeaVeil == null)
            {
                // Restrict the source full-screen pass to the water behind the boss.
                // The HUD, towers and links stay outside its draw order.
                LoopFx(ref entry.SeaVeil, entry, true, MaritusFx + "c2_screen", 1.68f);
                if (entry.SeaVeil != null)
                {
                    entry.SeaVeil.transform.localScale = new Vector3(9.6f, 8.6f, 1);
                    var veil = entry.SeaVeil.GetComponentInChildren<MeshRenderer>();
                    if (veil != null)
                    {
                        veil.sortingOrder = 170;
                        var block = new MaterialPropertyBlock();
                        veil.GetPropertyBlock(block);
                        block.SetFloat("_SeaField", 1f);
                        veil.SetPropertyBlock(block);
                    }
                }
            }
            if (phaseB && entry.SecondaryFx == null)
            {
                LoopFx(ref entry.SecondaryFx, entry, true, MaritusFx + "c2_buff_01", MaritusAltitude, 1.47f * fit, dir);
                if (entry.SecondaryFx != null)
                    foreach (var r in entry.SecondaryFx.GetComponentsInChildren<Renderer>(true))
                        r.sortingOrder = r.name == "lizi (1)" ? 432 : 327;
            }
            if (!alive)
            {
                LoopFx(ref entry.SecondaryFx, entry, false, MaritusFx + "c2_buff_01");
                LoopFx(ref entry.SeaVeil, entry, false, MaritusFx + "c2_screen");
                Flash(MaritusFx + "die", origin, 2.12f, 1.6f * fit, dir);
            }
        }

        private void MaritusGroundPulse(Vector3 feet)
        {
            var ground = CreateFx(MaritusFx + "c2_skill02_ground", transform, feet + Vector3.up * .04f, 1, 1);
            if (ground == null) return;
            // Project the three native floor meshes into the side view.
            ground.transform.localScale = new Vector3(6.8f, 1.12f, 1);
            foreach (var renderer in ground.GetComponentsInChildren<Renderer>(true))
                renderer.sortingOrder = renderer is MeshRenderer ? 171 : 323;
            _bursts.Add(new Burst { Root = ground, Remaining = 2.2f });
        }

        private static float EvolutionSignHeight(BattleUnitState unit) =>
            unit.Ability == UnitAbility.Breeder ? 2.35f : unit.Ability == UnitAbility.Gatherer ? 2.03f : 1.83f;

        private void SyncEvolutionMark(UnitViewEntry entry, BattleUnitState unit, bool active)
        {
            if (active && entry.EvolutionMark != null) return;
            // A second native symbol from the same family distinguishes an evolved
            // head in a crowd. The carrier's two passenger symbols remain separate.
            float scale = 2.18f * entry.AttachmentScale;
            LoopFx(ref entry.EvolutionMark, entry, active, "enemy_dsfull_buff_01",
                EvolutionSignHeight(unit) * entry.AttachmentScale - 1.02f * scale, scale);
            if (entry.EvolutionMark == null) return;
            var block = new MaterialPropertyBlock();
            foreach (var renderer in entry.EvolutionMark.GetComponentsInChildren<ParticleSystemRenderer>(true))
            {
                if (!renderer.enabled) continue;
                bool sign = renderer.name == "mark01";
                renderer.sortingOrder = sign ? 487 : 484;
                if (sign)
                {
                    if (_evolutionSign == null)
                    {
                        _evolutionSign = new Material(renderer.sharedMaterial);
                        _evolutionSign.EnableKeyword("TERRA_MARK");
                        _evolutionSign.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                        _ownedMaterials.Add(_evolutionSign);
                    }
                    renderer.sharedMaterial = _evolutionSign;
                    continue;
                }
                renderer.GetPropertyBlock(block);
                block.SetColor("_TintColor", new Color(.16f, .08f, .58f, .82f));
                renderer.SetPropertyBlock(block);
            }
        }

        private sealed class MaritusLink
        {
            public GameObject Root;
            public LineRenderer Ribbon;
            public readonly Vector3[] Points = new Vector3[RibbonSegments + 1];
            public bool Collective;
            public bool Seen;
            public int Density = -1;
        }

        private readonly Dictionary<long, MaritusLink> _maritusLinks = new Dictionary<long, MaritusLink>();
        private readonly List<long> _expiredLinks = new List<long>();

        private void SyncMaritusLinks()
        {
            foreach (var link in _maritusLinks.Values) link.Seen = false;
            var units = _sim.Units;
            int leftCount = 0, rightCount = 0, leftCasters = 0, rightCasters = 0;
            foreach (var unit in units)
            {
                if (!unit.IsAlive) continue;
                if (unit.IsSalviaTroop)
                {
                    if (unit.Side == FactionSide.Left) leftCount++; else rightCount++;
                }
                if (unit.IsMaritus && unit.MaritusPhaseTwo)
                {
                    if (unit.Side == FactionSide.Left) leftCasters++; else rightCasters++;
                }
            }
            // Build links after every visual has moved, including late births behind the caster.
            for (int i = 0; i < units.Count; i++)
            {
                BattleUnitState caster = units[i];
                if (!caster.IsMaritus || !caster.IsAlive || !_unitViews.TryGetValue(caster.UnitId, out var source)) continue;
                Vector3 from = source.LastWorldPos + Vector3.up * (2.23f * source.AttachmentScale + MaritusAltitude);
                if (source.Visual is ICombatVisual model && model.TryGetAnchor(MaritusMount, out var mount))
                    from = mount;
                for (int j = 0; j < units.Count; j++)
                {
                    BattleUnitState ally = units[j];
                    if (!ally.IsAlive || !ally.IsSalviaTroop || ally.Side != caster.Side ||
                        !caster.MaritusPhaseTwo && ally.EvolutionOwner != caster ||
                        !_unitViews.TryGetValue(ally.UnitId, out var recipient)) continue;
                    float height = caster.MaritusPhaseTwo ?
                        (ally.Ability == UnitAbility.Breeder ? .98f : .74f) : EvolutionSignHeight(ally);
                    var to = recipient.LastWorldPos + Vector3.up * (height * recipient.AttachmentScale);
                    int count = caster.Side == FactionSide.Left ? leftCount * leftCasters : rightCount * rightCasters;
                    DrawMaritusLink(caster, ally, from, to, caster.MaritusPhaseTwo ? Mathf.Min(count, 16) : 0);
                }
            }

            _expiredLinks.Clear();
            foreach (var pair in _maritusLinks)
                if (!pair.Value.Seen) _expiredLinks.Add(pair.Key);
            foreach (var id in _expiredLinks)
            {
                ReleaseMaritusLink(_maritusLinks[id]);
                _maritusLinks.Remove(id);
            }
        }

        private void DrawMaritusLink(BattleUnitState boss, BattleUnitState troop, Vector3 from, Vector3 to, int density)
        {
            long key = ((long)boss.UnitId << 32) | (uint)troop.UnitId;
            bool collective = boss.MaritusPhaseTwo;
            if (_maritusLinks.TryGetValue(key, out var link) && link.Collective != collective)
            {
                ReleaseMaritusLink(link);
                _maritusLinks.Remove(key);
                link = null;
            }
            if (link == null)
            {
                var go = CreateFx(MaritusFx + (collective ? "c1_line_02" : "c1_line_01"), transform, from, 1, 1);
                if (go == null) return;
                var line = go.GetComponentInChildren<LineRenderer>(true);
                if (line == null) { SafeDestroy(go); return; }
                // The thinner variant is for simultaneous links in phase two.
                line.sortingOrder = collective ? 420 : 421;
                if (_maritusRibbon != null) line.sharedMaterial = _maritusRibbon;
                line.positionCount = RibbonSegments + 1;
                line.textureMode = LineTextureMode.Stretch;
                link = new MaritusLink { Root = go, Ribbon = line, Collective = collective };
                _maritusLinks.Add(key, link);
            }
            if (link.Density != density)
            {
                link.Density = density;
                float crowd = Mathf.InverseLerp(2, 16, density);
                link.Ribbon.widthMultiplier = collective ? Mathf.Lerp(.078f, .055f, crowd) : .105f;
                link.Ribbon.startColor = link.Ribbon.endColor =
                    new Color(1, 1, 1, collective ? Mathf.Lerp(.78f, .37f, crowd) : .96f);
            }
            link.Root.transform.position = from;
            // Bend gently between the two live anchors. Arc and sway die away at
            // each end so that walking and near-vertical overlaps never flip the line.
            var delta = to - from;
            float length = delta.magnitude;
            float phase = troop.UnitId * 2.4f + boss.UnitId * .7f;
            float sway = Time.time * 2.15f + phase;
            float amplitude = Mathf.Min(length * .13f, collective ? .23f : .32f);
            float curl = Mathf.Sin(phase) * .55f;
            var normal = new Vector3(-delta.y, delta.x) / Mathf.Max(.01f, length);
            link.Points[0] = from;
            link.Points[RibbonSegments] = to;
            for (int i = 1; i < RibbonSegments; ++i)
            {
                float t = (float)i / RibbonSegments;
                float bow = amplitude * 4f * t * (1f - t);
                float ripple = .23f * Mathf.Sin(sway - 6.28f * t);
                link.Points[i] = from + delta * t + bow * (Vector3.up * (.36f + .44f * t) + normal * (curl + ripple));
            }
            link.Ribbon.SetPositions(link.Points);
            link.Seen = true;
        }

        private void ReleaseMaritusLink(MaritusLink link)
        {
            if (link.Ribbon != null)
            {
                var end = CreateFx(MaritusFx + "c1_line_01_end", transform, link.Root.transform.position, 1, 1);
                if (end != null)
                {
                    var line = end.GetComponentInChildren<LineRenderer>(true);
                    if (line != null)
                    {
                        line.sortingOrder = link.Ribbon.sortingOrder;
                        line.sharedMaterial = link.Ribbon.sharedMaterial;
                        line.widthMultiplier = link.Ribbon.widthMultiplier;
                        line.textureMode = link.Ribbon.textureMode;
                        line.startColor = line.endColor = link.Ribbon.startColor;
                        line.positionCount = link.Points.Length;
                        line.SetPositions(link.Points);
                    }
                    _bursts.Add(new Burst { Root = end, Remaining = .5f });
                }
            }
            SafeDestroy(link.Root);
        }

        private void ClearMaritusLinks()
        {
            foreach (var link in _maritusLinks.Values) SafeDestroy(link.Root);
            _maritusLinks.Clear();
            _expiredLinks.Clear();
            _maritusRibbon = null;
            _evolutionSign = null;
        }
    }
}
