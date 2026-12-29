using System.Collections.Generic;
using ArknightsPlinko.Battle;
using ArknightsPlinko.Core;
using ArknightsPlinko.Data;
using UnityEngine;

namespace ArknightsPlinko.UI
{
    // Owned by MatchController. The match owns the event bus and clears it on restart.
    internal sealed partial class BattleAudio
    {
        private enum Group { Troop, Specialist, Boss, Skill, UI }

        private sealed class Cue
        {
            public readonly AudioClip Clip;
            public readonly float Gain, Gap, Start, End, PitchSpread;
            public readonly int MaxVoices;
            public readonly Group Priority;

            public Cue(string name, float gain, float gap, Group priority, float start = 0f, float end = 0f,
                float pitchSpread = 0f, int maxVoices = 0)
            {
                Clip = Resources.Load<AudioClip>("BattleSfx/" + name);
                Gain = gain;
                Gap = gap;
                Priority = priority;
                Start = start;
                End = end;
                PitchSpread = pitchSpread;
                MaxVoices = maxVoices;
            }
        }

        // Calibrated from the loudest 50 ms RMS and sample peak of each original WAV.
        // Gaps are real seconds even at 4x. One AoE hit or blade wave has one audible onset.
        private readonly Cue Grenade = new Cue("e_skill_skulsrshot", 0.160f, .24f, Group.Boss);
        private readonly Cue Explosion = new Cue("e_skill_skulsrexplo", 0.200f, .28f, Group.Boss);
        private readonly Cue Slam = new Cue("e_skill_skulsrsword", 0.200f, .24f, Group.Boss);
        private readonly Cue Axe = new Cue("e_atk_bldkgtpol_n", 0.080f, .36f, Group.Boss);
        private readonly Cue AxeHit = new Cue("e_imp_bldkgtpol_n", 0.129f, .22f, Group.Boss);
        private readonly Cue Sword = new Cue("e_atk_bldkgtsword", 0.133f, .36f, Group.Boss);
        private readonly Cue SwordHit = new Cue("e_imp_bldkgtsword", 0.124f, .22f, Group.Boss);
        private readonly Cue AxeOn = new Cue("e_skill_bldkgtaxeon", 0.177f, .8f, Group.Skill);
        private readonly Cue SwordOn = new Cue("e_skill_bldkgtswordon", 0.100f, 1.2f, Group.Skill);
        private readonly Cue Summon = new Cue("e_skill_bldkgtsummon", 0.229f, 1.1f, Group.Skill);
        private readonly Cue Revive = new Cue("e_skill_bldkgtrebirth", 0.144f, .65f, Group.Skill);
        private readonly Cue BladeHit = new Cue("p_imp_darkatana_n", 0.125f, .16f, Group.Troop);
        private readonly Cue Slash = new Cue("e_atk_sword_n", 0.072f, .18f, Group.Troop);
        private readonly Cue SlashHit = new Cue("p_imp_swordtie", 0.120f, .16f, Group.Troop);
        private readonly Cue Shield = new Cue("e_atk_soldiershield", 0.077f, .2f, Group.Troop);
        private readonly Cue BluntHit = new Cue("e_imp_blunt_n", 0.102f, .18f, Group.Troop);
        private readonly Cue ShortHit = new Cue("e_imp_shortsword", 0.132f, .18f, Group.Troop);
        private readonly Cue Arrow = new Cue("e_atk_arrow_n", 0.586f, .14f, Group.Troop);
        private readonly Cue ArrowHit = new Cue("e_imp_arrow_n", 0.398f, .15f, Group.Troop);
        private readonly Cue Tower = new Cue("e_atk_magic_n", 0.067f, .26f, Group.Troop);
        private readonly Cue TowerHit = new Cue("e_imp_magic_n", 0.067f, .25f, Group.Troop);
        private readonly Cue Heal = new Cue("b_char_recover", 0.568f, .45f, Group.Troop);
        private readonly Cue SpeedUp = new Cue("e_atk_speedup", 0.618f, .6f, Group.Skill);
        private readonly Cue BossEnter = new Cue("e_atk_bossappear", 0.156f, 3f, Group.Skill);
        private readonly Cue Death = new Cue("b_enemy_dead_n", 0.053f, .38f, Group.Troop);
        private readonly Cue BossDeath = new Cue("b_enemy_dead_h", 0.329f, .7f, Group.Skill);
        private readonly Cue Alarm = new Cue("b_ui_dooralarm", 0.639f, 1.2f, Group.Skill);
        private readonly Cue Victory = new Cue("b_ui_win", 0.227f, 2f, Group.UI);
        private readonly Cue Pause = new Cue("b_ui_applypause", 0.315f, .1f, Group.UI);
        private readonly Cue Speed = new Cue("b_ui_applyspeedup", 0.253f, .1f, Group.UI);

        // EP02: verified per-action banks and projectile/Buff hooks. Offsets in source
        // seconds move the transient onto the contact frame. Keep the original PCM intact.
        private readonly Cue TerraEntry = new Cue("e_atk_bossappear", .076f, 9f, Group.Skill, 0f, 1.46f);
        private readonly Cue TerraHeal = new Cue("b_char_recover", .276f, 2.6f, Group.Troop);
        private readonly Cue TerraDeath = new Cue("b_enemy_dead_n", .026f, .86f, Group.Troop, .040f, .63f);
        private readonly Cue FamilyDeath = new Cue("e_imp_spiritdie", .118f, .90f, Group.Troop, .04f, .84f);
        private readonly Cue LeaderDeath = new Cue("e_atk_dmdead", .100f, 1.7f, Group.Skill, .080f, 1.10f);
        private readonly Cue LeaderCast = new Cue("e_atk_dmfttr_d", .108f, .65f, Group.Skill, .045f, .38f);
        private readonly Cue LeaderShot = new Cue("e_atk_dmbullet_n", .087f, .34f, Group.Boss, .170f, .55f);
        private readonly Cue LeaderHit = new Cue("e_imp_dmbullet_n", .092f, .245f, Group.Boss, .028f, .35f);
        private readonly Cue LeaderVolley = new Cue("e_atk_dmbulleth_n", .078f, .34f, Group.Boss, .283f, .63f);
        private readonly Cue SpearStart = new Cue("e_atk_dmspear_n", .054f, .34f, Group.Boss, .052f);
        private readonly Cue SpearHit = new Cue("e_imp_dmspear_n", .080f, .21f, Group.Boss, 0, .32f);
        private readonly Cue SpearCombo = new Cue("e_atk_dmspearh_n", .062f, .34f, Group.Boss, .045f, .44f);
        private readonly Cue SpearComboHit = new Cue("e_imp_dmspearh_n", .093f, .18f, Group.Boss, .016f, .43f);
        private readonly Cue ArsonStart = new Cue("e_atk_dmspear_h", .052f, 1.1f, Group.Skill, .24f, .97f);
        private readonly Cue ArsonFire = new Cue("e_imp_dmspear_h", .058f, .89f, Group.Skill, .29f, 1.28f);
        private readonly Cue SealBurst = new Cue("e_imp_dmfttr_d", .104f, .44f, Group.Skill, .006f, .49f);
        private readonly Cue Sacrifice = new Cue("e_atk_dmburn", .063f, .80f, Group.Skill, .010f, .89f);
        private readonly Cue Offering = new Cue("e_atk_dmoffer_d", .062f, .80f, Group.Skill, .128f, 1.12f);
        private readonly Cue FireGrass = new Cue("a_bat_fire", .066f, 1.4f, Group.Skill, .015f, 1.16f);
        private readonly Cue Scorch = new Cue("b_char_fireharm", .078f, .65f, Group.Boss, .082f, .95f);
        private readonly Cue EmberBorn = new Cue("e_skill_skeletonreborn", .043f, .85f, Group.Troop, .020f, .75f);
        private readonly Cue Ember = new Cue("e_atk_reborn_n", .032f, .85f, Group.Troop, .105f, .99f);
        private readonly Cue NewLife = new Cue("e_skill_reborn", .068f, 1.5f, Group.Troop, .095f, .77f);
        private readonly Cue FlameSword = new Cue("e_imp_mediumsword", .052f, .25f, Group.Troop, .043f, .36f);
        // Both casters share the same official banks, including their retrigger limits.
        private readonly Cue MagicCast = new Cue("e_atk_magic_m", .025f, .36f, Group.Troop, 0f, .81f);
        private readonly Cue MagicHit = new Cue("e_imp_magic_m", .041f, .30f, Group.Troop, .018f, .51f);
        private readonly Cue FlameBlast = new Cue("e_atk_robotfire", .047f, .57f, Group.Troop, .012f, .78f);
        private readonly Cue FlameBlastHit = new Cue("e_atk_punchrot", .205f, .57f, Group.Troop, .169f, .57f);
        private readonly Cue GuardHit = new Cue("e_imp_blkswd_h", .045f, .30f, Group.Troop, .175f, .52f);
        private readonly Cue FearCast = new Cue("e_atk_fearcage", .087f, .82f, Group.Skill, 0f, .60f);
        private readonly Cue FearHit = new Cue("e_imp_fearcage", .056f, .82f, Group.Skill, 0f, .54f);
        // The B_Attack bank contains both strikes. Each slice needs its own successful
        // contact (Spine frames 19 and 28). Never schedule the second claw on a timer.
        private readonly Cue WolfClaw = new Cue("e_imp_wlfmster_h", .123f, .24f, Group.Boss, .051f, .248f);
        private readonly Cue WolfSecond = new Cue("e_imp_wlfmster_h", .115f, .24f, Group.Boss, .287f, .53f);
        private readonly Cue WolfDeath = new Cue("e_skill_wlfmsterdie", .058f, 4.6f, Group.Skill, 0f, 1.83f);
        private readonly Cue KnifeHit = new Cue("e_imp_sword_n", .315f, .25f, Group.Troop, .009f, .27f);
        private readonly Cue CarStart = new Cue("e_atk_carcrash", .045f, .62f, Group.Troop, .015f, .56f);
        private readonly Cue CarHit = new Cue("e_imp_carcrash", .031f, .36f, Group.Troop, 0f, .52f);
        private readonly Cue CarWreck = new Cue("e_imp_carcrush_1", .050f, .86f, Group.Troop, 0f, .88f);
        private readonly Cue CleanerShot = new Cue("e_atk_crossbow_d", .109f, .33f, Group.Troop, .044f);
        private readonly Cue CleanerHit = new Cue("e_imp_crossbow_d", .080f, .23f, Group.Troop, .038f, .34f);
        private readonly Cue ExecutionShot = new Cue("e_atk_crossbow_d", .115f, .31f, Group.Specialist, .044f);
        private readonly Cue ExecutionHit = new Cue("e_imp_crossbow_d", .089f, .21f, Group.Specialist, .038f, .34f);

        private sealed class Voice
        {
            public readonly AudioSource Source;
            public Cue Sound;
            public float Started;
            public float FadeAt;
            public int Owner;

            public Voice(GameObject owner)
            {
                Source = owner.AddComponent<AudioSource>();
                Source.playOnAwake = false;
                Source.spatialBlend = 0;
                Source.dopplerLevel = 0;
            }
        }

        private readonly Voice[] _voices = new Voice[7];
        private readonly Voice _ui;
        private readonly Dictionary<Cue, float> _next = new Dictionary<Cue, float>();
        private float _master, _duckUntil, _nextTroop, _duck = 1f, _density = 1f;
        private bool _paused, _ep02;
        // Offline capture can render several seconds in a fraction of a wall second.
        // Use the actual mixer timeline for the EP02 voice budget and gain envelopes.
        private float MixClock => _ep02 ? (float)AudioSettings.dspTime : Time.unscaledTime;
        private float _lastMix;

        // Coalesce simultaneous requests and follow the animation clock through pauses and speed changes.
        private struct DelayedSound
        {
            public Cue Sound;
            public FactionSide Side;
            public float Due;
            public int Owner;

            public void Schedule(Cue cue, FactionSide side, float delay, int owner = 0)
            {
                if (Sound != null) return;
                Sound = cue;
                Side = side;
                Due = Time.time + delay;
                Owner = owner;
            }
        }
        private DelayedSound _soldierDeath, _newLife;

        public BattleAudio(Transform parent)
        {
            var root = new GameObject("BattleSfx");
            root.transform.SetParent(parent, false);
            for (int i = 0; i < _voices.Length; ++i) _voices[i] = new Voice(root);
            _ui = new Voice(root);
        }

        public void Bind(MatchEventBus bus, float volume, bool ep02, MatchSetupSO setup = null)
        {
            _master = volume;
            _ep02 = ep02;
            _lastMix = MixClock;
            BindEpisodeThree(bus, setup);
            bus.Subscribe<CombatActionEvent>(OnAction);
            bus.Subscribe<TerraEvent>(e =>
            {
                switch (e.Cue)
                {
                    case TerraCue.Detonate: Play(SealBurst, e.Side); break;
                    case TerraCue.Reeds: Play(FireGrass, e.Side); break;
                    case TerraCue.Ignite: Play(FlameBlast, e.Side, true); break;
                    case TerraCue.EmberBorn: Play(EmberBorn, e.Side); break;
                    case TerraCue.NewLife: _newLife.Schedule(NewLife, e.Side, 1f); break;
                    case TerraCue.Reborn: Play(Ember, e.Side); break;
                    case TerraCue.CarDestroyed:
                    case TerraCue.Car: Play(CarWreck, e.Side, true); break;
                    case TerraCue.FearCage: Play(FearHit, e.Side); break;
                    case TerraCue.Shield: Play(Offering, e.Side); break;
                    case TerraCue.Kindle: Play(ArsonFire, e.Side); break;
                }
            });
            bus.Subscribe<UnitDamagedEvent>(e => Impact(e.HitKind, e.SourceDefinitionId, e.SourceSide, true));
            bus.Subscribe<BaseDamagedEvent>(e => Impact(e.HitKind, e.SourceDefinitionId,
                e.Side == FactionSide.Left ? FactionSide.Right : FactionSide.Left, false));
            bus.Subscribe<ProjectileDetonatedEvent>(e => {
                if (e.IsSkullGrenade) Play(Explosion, e.Side); // Even a miss detonates.
            });
            bus.Subscribe<UnitSpawnedEvent>(e => {
                if (e.Definition.archetype == UnitArchetype.Boss)
                    Play(e.Definition.ability == UnitAbility.Eblana || e.Definition.ability == UnitAbility.Zaaro ||
                         e.Definition.ability == UnitAbility.Maritus || e.Definition.ability == UnitAbility.Xinxing
                        ? TerraEntry : BossEnter, e.Side);
            });
            bus.Subscribe<UnitDiedEvent>(e => {
                if (e.Definition == null || e.Definition.ability == UnitAbility.SponsorDrone ||
                    e.Definition.ability == UnitAbility.BloodBlade) return;
                switch (e.Definition.ability)
                {
                    case UnitAbility.Relic: return;
                    case UnitAbility.Maritus: EndLink(e.UnitId); Play(SeaDeath, e.Side); return;
                    case UnitAbility.Breeder:
                    case UnitAbility.Mingjian:
                    case UnitAbility.Xintao:
                    case UnitAbility.Tanghuang:
                    case UnitAbility.Predator:
                    case UnitAbility.Gatherer: Play(TerraDeath, e.Side); return;
                    case UnitAbility.Zaaro: Play(WolfDeath, e.Side); return;
                    case UnitAbility.Eblana: Play(LeaderDeath, e.Side); return;
                    case UnitAbility.FamilySoldier: _soldierDeath.Schedule(FamilyDeath, e.Side, .5f); return;
                    case UnitAbility.FlameSoldier: Play(TerraDeath, e.Side); return;
                    // Destruction cues are on the actual explosion or unloading frame.
                    // Do not layer a generic death on those or on unverified units.
                    case UnitAbility.Igniter:
                    case UnitAbility.FlameGuard:
                    case UnitAbility.FamilyCaster:
                    case UnitAbility.FamilyCar:
                    case UnitAbility.Cleaner: return;
                }
                Play(e.Definition.archetype == UnitArchetype.Boss ? BossDeath : Death, e.Side);
            });
            bus.Subscribe<UnitHealedEvent>(e => Play(_ep02 ? TerraHeal : Heal, e.Side));
            bus.Subscribe<TowerAttackedEvent>(e => {
                if (e.Fired) Play(Tower, e.Side);
            });
            bus.Subscribe<BaseEmergencyPurgeEvent>(e => Play(Alarm, e.DefendingSide));
            bus.Subscribe<MatchEndedEvent>(e => {
                _soldierDeath = _newLife = default;
                _splitEnd = default;
                EndLink();
                Play(Victory);
            });
        }

        private void OnAction(CombatActionEvent e)
        {
            if (e.Action == CombatAction.Windup &&
                (e.Definition.ability == UnitAbility.Xinxing || e.Definition.ability == UnitAbility.Gatherer))
            {
                if (e.PalsyPending) return;
                Play(e.Definition.ability == UnitAbility.Xinxing ? Halberd : Coral, e.Side,
                    windup: e.Definition.attackInterval * e.Definition.attackWindupRatio);
                return;
            }
            switch (e.Action)
            {
                case CombatAction.SummonBlades: Play(Summon, e.Side); return;
                case CombatAction.Revive: Play(Revive, e.Side); return;
                case CombatAction.Launch:
                    if (e.Definition.ability == UnitAbility.Eblana) Play(e.SecondForm ? LeaderVolley : LeaderShot, e.Side);
                    else if (e.Mode == AttackMode.Grenade) Play(Grenade, e.Side);
                    else if (e.Definition.unitId == "enemy_1003_ncbow" || e.Definition.unitId == "enemy_1179_aruarw")
                        Play(Arrow, e.Side);
                    return;
            }

            if (e.Mode == AttackMode.Terror) { Play(FearCast, e.Side); return; }
            if (e.Definition.ability == UnitAbility.Eblana)
            {
                if (e.Mode == AttackMode.Dominion) Play(LeaderCast, e.Side);
                else if (e.Mode == AttackMode.Sacrifice) Play(Sacrifice, e.Side);
                else if (e.Mode == AttackMode.LeaderMelee) Play(e.SecondForm ? SpearCombo : SpearStart, e.Side);
                else if (e.Mode == AttackMode.Kindle) Play(ArsonStart, e.Side);
                return;
            }
            if (e.Definition.ability == UnitAbility.FamilyCaster || e.Definition.ability == UnitAbility.Igniter)
            {
                Play(MagicCast, e.Side, windup: e.Definition.attackInterval * e.Definition.attackWindupRatio);
                return;
            }
            if (e.Definition.ability == UnitAbility.Cleaner) { Play(e.Executing ? ExecutionShot : CleanerShot, e.Side); return; }
            if (e.Definition.ability == UnitAbility.FamilyCar) { Play(CarStart, e.Side); return; }
            if (e.Definition.ability == UnitAbility.BloodKnight)
            {
                if (e.Mode == AttackMode.BloodBind) Play(e.SecondForm ? SwordOn : AxeOn, e.Side);
                else Play(e.SecondForm ? Sword : Axe, e.Side);
                return;
            }
            switch (e.Definition.unitId)
            {
                case "enemy_1102_sdkght": Play(Slash, e.Side); break;
                case "enemy_1006_shield": Play(Shield, e.Side); break;
            }
        }

        private void Impact(HitEffectKind kind, string source, FactionSide side, bool unitHit)
        {
            if (EpisodeThreeImpact(kind, source, side, unitHit)) return;
            switch (kind)
            {
                case HitEffectKind.Scorch: Play(Scorch, side); return;
                case HitEffectKind.ScorchTick: return;
                case HitEffectKind.Execution: Play(ExecutionHit, side, true); return;
                case HitEffectKind.WolfSecond: Play(WolfSecond, side); return;
                case HitEffectKind.LeaderSpear: Play(SpearHit, side, true); return;
                case HitEffectKind.LeaderSweep:
                case HitEffectKind.LeaderThrust: Play(SpearComboHit, side, true); return;
                case HitEffectKind.Ignition: Play(FlameBlastHit, side, true); return;
                case HitEffectKind.Terror:
                case HitEffectKind.Dominion:
                    return; // One cue at the cast or explosion, not one per target.
                case HitEffectKind.SkullSlam: Play(Slam, side); return;
                case HitEffectKind.BloodStrike: Play(AxeHit, side); return;
                case HitEffectKind.BloodShot: Play(SwordHit, side); return;
                case HitEffectKind.TowerArts: Play(TowerHit, side); return;
                case HitEffectKind.SponsorDrone: Play(SpeedUp, side); return;
                case HitEffectKind.ArrowPierce:
                    // Skip the quiet lead-in of e_imp_arrow_n. Its main transient peaks at 41 ms.
                    bool bolt = source == "enemy_1003_ncbow" || source == "enemy_1179_aruarw";
                    Play(ArrowHit, side, contact: bolt);
                    return;
            }
            switch (source)
            {
                case "enemy_1288_duskls": if (unitHit) Play(FlameSword, side, true); break;
                case "enemy_1290_duflm":
                case "enemy_1280_sgmag": Play(MagicHit, side, true); break;
                case "enemy_1292_duskld": Play(GuardHit, side, true); break;
                case "enemy_1536_ncrmcr": Play(LeaderHit, side); break;
                case "enemy_1277_sgman": if (unitHit) Play(KnifeHit, side, true); break;
                case "enemy_1281_sgcar": Play(CarHit, side, true); break;
                case "enemy_1283_sgkill": Play(CleanerHit, side, true); break;
                case "enemy_1535_wlfmster": Play(WolfClaw, side, true); break;
                case "enemy_1002_nsabr": if (unitHit) Play(SlashHit, side, contact: true); break;
                case "enemy_1006_shield": Play(BluntHit, side); break;
                case "enemy_1099_nbkght": if (unitHit) Play(BladeHit, side, contact: true); break;
                case "enemy_1102_sdkght": Play(ShortHit, side); break;
            }
        }

        private Voice Allocate(Group priority, float now, bool contact)
        {
            if (priority == Group.UI) return _ui;
            Voice free = null, oldest = null;
            int troops = 0;
            foreach (Voice v in _voices)
            {
                if (v.Sound == null || (!v.Source.isPlaying && v.Started < now))
                {
                    if (free == null) free = v;
                    continue;
                }
                if (v.Sound.Priority == Group.Troop) troops++;
                if (v.Sound.Priority >= priority) continue;
                if (oldest == null || v.Sound.Priority < oldest.Sound.Priority ||
                    (v.Sound.Priority == oldest.Sound.Priority && v.Started < oldest.Started)) oldest = v;
            }
            if (priority == Group.Troop)
            {
                int limit = Time.timeScale > 1f ? 3 : 4;
                // Reserve a voice for contact. A crowd of casters must not fill the
                // entire foreground with windups before a single projectile arrives.
                if (_ep02 && !contact) limit = 2;
                if (troops >= limit) return null;
            }
            return free ?? oldest;
        }

        private void Play(Cue cue, FactionSide? side = null, bool contact = false, float windup = 0f, int owner = 0)
        {
            if (cue.Clip == null || _master <= 0 || (_paused && cue.Priority != Group.UI)) return;
            float now = MixClock;
            if (_next.TryGetValue(cue, out float until) && now < until) return;
            // Do not let a launch or another troop's windup suppress a simultaneous contact.
            if (cue.Priority == Group.Troop && !contact && now < _nextTroop) return;
            Voice v = Retrigger(cue) ?? Allocate(cue.Priority, now, contact);
            if (v == null) return;

            _next[cue] = now + cue.Gap;
            if (cue.Priority == Group.Troop)
                _nextTroop = now + (Time.timeScale > 1f ? .095f : .055f);
            else if (cue.Priority != Group.UI || cue == Victory)
                _duckUntil = Mathf.Max(_duckUntil, now + (cue.Priority == Group.Specialist ? .17f : cue.Priority == Group.Boss ? .32f : .8f));

            v.Source.Stop();
            v.Sound = cue;
            v.Started = now;
            v.Owner = owner;
            // A_Die / Revive_Loop / Revive_End, then B_Skill_1 with two .2s crossfades.
            v.FadeAt = cue == Reborn ? Time.time + RebornDuration :
                cue == LinkStart ? Time.time + .5667f + 4f + .5f - .4f : float.PositiveInfinity;
            v.Source.clip = cue.Clip;
            v.Source.pitch = cue.PitchSpread == 0 ? 1f : 1f + cue.PitchSpread * (2f * (float)_pitch.NextDouble() - 1f);
            float offset = cue.Start;
            if (contact && cue == ArrowHit)
                offset = .038f;
            // Faster playback shortens the animation lead-in but must not pitch-shift the sound.
            if ((cue == CleanerShot || cue == ExecutionShot) && Time.timeScale > 1f)
                offset = .445f - .400f / Time.timeScale;
            if (cue == MagicCast) offset = Mathf.Max(0, .555f - windup / Mathf.Max(.01f, Time.timeScale));
            if (cue == Halberd || cue == Coral)
                offset = Mathf.Max(0f, (cue == Halberd ? .708f : .289f) -
                    windup * v.Source.pitch / Mathf.Max(.01f, Time.timeScale));
            // A pooled voice may have just played a trimmed, longer effect.
            // Reset its cursor even for an untrimmed impact, before Play seeks.
            v.Source.timeSamples = Mathf.Clamp(Mathf.RoundToInt(cue.Clip.frequency * offset),
                0, Mathf.Max(0, cue.Clip.samples - 1));
            v.Source.panStereo = !side.HasValue ? 0 : side == FactionSide.Left ? -.14f : .14f;
            v.Source.volume = Gain(cue);
            v.Source.Play();
        }

        private float Gain(Cue cue)
        {
            float gain = _master * cue.Gain;
            if (cue.Priority == Group.UI) return gain;
            if (_ep02) gain *= 2.10f;
            return gain * _density * (cue.Priority == Group.Troop ? _duck : 1f);
        }

        private void PlayDue(ref DelayedSound pending)
        {
            if (pending.Sound == null || _paused || Time.time < pending.Due) return;
            Play(pending.Sound, pending.Side);
            pending = default;
        }

        public void UpdateMix(float volume)
        {
            _master = volume;
            PlayDue(ref _soldierDeath);
            PlayDue(ref _newLife);
            PlayDue(ref _splitEnd);
            PlayDue(ref _evolutionEnd);
            PlayPendingLinks();
            float now = MixClock;
            float delta = _ep02 ? Mathf.Clamp(now - _lastMix, 0f, .1f) : Time.unscaledDeltaTime;
            _lastMix = now;
            int count = 0;
            foreach (Voice v in _voices)
                if (v.Source.isPlaying) count++;
            // Compensate for summed power above three simultaneous voices. Recover slowly between volleys.
            float target = count <= 3 ? 1f : Mathf.Sqrt(3f / count);
            if (_ep02 && count > 4) target *= .89f;
            _density = Mathf.MoveTowards(_density, target, delta * (target < _density ? 12f : 1.5f));
            bool ducking = now < _duckUntil;
            _duck = Mathf.MoveTowards(_duck, ducking ? .46f : 1f, delta * (ducking ? 16f : 3f));
            if (_ui.Sound != null) _ui.Source.volume = Gain(_ui.Sound);
            foreach (Voice v in _voices)
            {
                if (v.Sound == null) continue;
                float gain = Gain(v.Sound);
                if ((v.Sound == LinkStart || v.Sound == Reborn) && Time.time >= v.FadeAt)
                {
                    float fade = Mathf.Clamp01(1f - (Time.time - v.FadeAt) / .2f);
                    if (fade <= 0f) { v.Source.Stop(); v.Sound = null; continue; }
                    gain *= fade;
                }
                // Measure in the source's own time so pausing and changing game speed
                // do not cut off a sound. Free silent tails before they can block hits.
                if (v.Sound.End > 0 && v.Source.isPlaying)
                {
                    float left = v.Sound.End - v.Source.time;
                    if (left <= 0)
                    {
                        v.Source.Stop();
                        v.Sound = null;
                        continue;
                    }
                    gain *= Mathf.Clamp01(left / Mathf.Min(.48f, (v.Sound.End - v.Sound.Start) * .28f));
                }
                v.Source.volume = gain;
            }
        }

        public void OnSpeedChanged(float speed)
        {
            bool pause = speed == 0;
            if (pause != _paused)
            {
                _paused = pause;
                foreach (Voice v in _voices)
                    if (pause) v.Source.Pause();
                    else v.Source.UnPause();
                Play(Pause);
            }
            else Play(Speed);
        }

        public void Stop()
        {
            foreach (Voice v in _voices)
            {
                if (v.Source != null)
                {
                    v.Source.Stop();
                    v.Source.clip = null;
                }
                v.Sound = null;
            }
            if (_ui.Source != null)
            {
                _ui.Source.Stop();
                _ui.Source.clip = null;
            }
            _ui.Sound = null;
            _paused = false;
            _soldierDeath = _newLife = default;
            _splitEnd = _evolutionEnd = default;
            _links.Clear();
            _next.Clear();
            _nextTroop = _duckUntil = 0;
            _density = _duck = 1f;
        }
    }
}
