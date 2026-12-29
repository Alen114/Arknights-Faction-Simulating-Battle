using System.Collections.Generic;
using ArknightsPlinko.Battle;
using ArknightsPlinko.Core;
using ArknightsPlinko.Data;
using UnityEngine;

namespace ArknightsPlinko.UI
{
    internal sealed partial class BattleAudio
    {
        // EP03. Names refer to the original local banks. START and HIT intentionally
        // differ: the halberd recording contains the swing, the paperweight only contact.
        private readonly Cue Stamp = new Cue("EP03/e_imp_general_n", .057f, .24f, Group.Troop, .017f, .32f, .2f, 2);
        private readonly Cue Paperweight = new Cue("EP03/e_imp_paperweight", .046f, .26f, Group.Troop, .018f, .38f, .2f, 2);
        private readonly Cue CopperHit = new Cue("EP03/e_imp_fragility_n", .039f, .38f, Group.Troop, 0, .68f, .2f, 1);
        private readonly Cue CopperLight = new Cue("EP03/e_skill_copperlamp", .158f, 1.1f, Group.Skill, .09f, 1.8f, .2f, 1);
        private readonly Cue Halberd = new Cue("EP03/e_imp_halberd", .100f, .34f, Group.Boss, 0, 1.26f, .2f);
        private readonly Cue PredatorHit = new Cue("EP03/e_imp_vibe_h", .093f, .22f, Group.Troop, .008f, .37f, .2f, 2);
        private readonly Cue Coral = new Cue("EP03/e_atk_coral", .066f, .39f, Group.Troop, 0, .73f, .2f, 2);
        private readonly Cue CoralHit = new Cue("EP03/e_imp_vibe_n", .106f, .25f, Group.Troop, .108f, .46f, .2f, 2);
        private readonly Cue SplitStart = new Cue("EP03/e_atk_cldvsnad", .059f, .47f, Group.Specialist, .015f, .59f, .2f, 2);
        private readonly Cue SplitEnd = new Cue("EP03/e_imp_cldvsnad", .060f, .45f, Group.Specialist, .006f, .60f, .2f, 2);
        private readonly Cue CrabHit = new Cue("EP03/e_imp_crab_n", .059f, .24f, Group.Troop, .006f, .33f, .2f, 2);
        private readonly Cue EvolutionStart = new Cue("EP03/e_atk_intsfygde", .078f, .86f, Group.Skill, .014f, 1.16f, .2f, 2);
        private readonly Cue EvolutionEnd = new Cue("EP03/e_atk_intsfysemnstr", .071f, .77f, Group.Boss, 0, .97f, .2f, 2);
        private readonly Cue Reborn = new Cue("EP03/e_atk_depsmstre", .063f, 1f, Group.Skill, 0, 0, 0, 2);
        private readonly Cue LinkStart = new Cue("EP03/e_atk_grpnvncblry", .042f, 1.6f, Group.Skill, 0, 0, .2f, 2);
        private readonly Cue LinkPulse = new Cue("EP03/e_atk_ersndbflnk", .065f, 1f, Group.Boss, .018f, .98f, .2f, 2);
        private readonly Cue SeaDeath = new Cue("EP03/e_atk_depsmstrdd", .091f, 1.4f, Group.Skill, .11f, 1.57f, .2f, 2);
        private readonly Cue NeuralBreak = new Cue("EP03/b_char_energyharm", .073f, .61f, Group.Boss, .008f, .96f, 0, 2);
        private readonly Cue PalsyBreak = new Cue("EP03/p_imp_plysbrk", .050f, .15f, Group.Specialist, 0, 0, .2f, 2);
        private readonly Cue ReachedExit = new Cue("EP03/b_ui_alarmenter", .150f, .95f, Group.Skill, 0, 1.36f, 0, 1);
        private readonly Cue RelicUpgrade = new Cue("EP03/b_ui_enemylevelup", .45f, .61f, Group.Specialist, .006f, .53f, .2f, 1);

        // Private stream: pitch variation never consumes combat or board random numbers.
        private System.Random _pitch;
        private DelayedSound _splitEnd, _evolutionEnd;
        private const float RebornDuration = 1.924f;
        private readonly List<DelayedSound> _links = new List<DelayedSound>();

        private void BindEpisodeThree(MatchEventBus bus, MatchSetupSO setup)
        {
            _pitch = new System.Random(1703);
            bus.Subscribe<EpisodeThreeEvent>(OnEpisodeThree);
            if (setup == null) return;
            bus.Subscribe<FactionSkillStateChangedEvent>(e =>
            {
                if (e.StackPercent <= 0 || (e.CurrentCharge != 0 && e.CurrentCharge != e.RequiredCharge)) return;
                var faction = e.Side == FactionSide.Left ? setup.leftFaction : setup.rightFaction;
                if (faction.factionSkill.kind == FactionSkillKind.RelicAmplification)
                    Play(RelicUpgrade, e.Side);
            });
        }

        private void OnEpisodeThree(EpisodeThreeEvent e)
        {
            switch (e.Cue)
            {
                case EpisodeThreeCue.Conceal: Play(CopperLight, e.Side); break;
                case EpisodeThreeCue.DivisionPulse:
                    // The faction skill reuses the native stress-split bank once for the wave.
                    Play(SplitStart, e.Side);
                    break;
                case EpisodeThreeCue.Division:
                case EpisodeThreeCue.Stress:
                    if (e.Cue == EpisodeThreeCue.Stress) Play(SplitStart, e.Side);
                    _splitEnd.Schedule(SplitEnd, e.Side, 1.833f / 1.5f);
                    break;
                case EpisodeThreeCue.Evolve:
                    if (_evolutionEnd.Sound != null && _evolutionEnd.Owner == e.UnitId) break;
                    Play(EvolutionStart, e.Side);
                    _evolutionEnd.Schedule(EvolutionEnd, e.Side, 2f, e.UnitId);
                    break;
                case EpisodeThreeCue.Link:
                    if (_evolutionEnd.Owner == e.UnitId) _evolutionEnd = default;
                    Play(Reborn, e.Side, owner: e.UnitId);
                    var link = new DelayedSound();
                    link.Schedule(LinkStart, e.Side, RebornDuration, e.UnitId);
                    _links.Add(link);
                    break;
                case EpisodeThreeCue.Empower:
                    // The new attack pulse uses B_Skill_2 and its original start sound.
                    Play(LinkPulse, e.Side);
                    break;
                case EpisodeThreeCue.NeuralBurst: Play(NeuralBreak, e.Side); break;
                case EpisodeThreeCue.Paralysis: Play(PalsyBreak, e.Side); break;
            }
        }

        private bool EpisodeThreeImpact(HitEffectKind kind, string source, FactionSide side, bool unitHit)
        {
            if (kind == HitEffectKind.RelicImpact) { Play(ReachedExit, side); return true; }
            if (kind == HitEffectKind.NeuralBurst || kind == HitEffectKind.LinkLoss) return true;
            switch (source)
            {
                case "enemy_1195_sfyin_2": if (unitHit) Play(Stamp, side, true); return true;
                case "enemy_1201_sfzhi_2": Play(Paperweight, side, true); return true;
                case "enemy_1209_sfden_2": Play(CopperHit, side, true); return true;
                case "enemy_1433_dsbasi_2": if (unitHit) Play(PredatorHit, side, true); return true;
                case "enemy_1436_dsdivi_2": Play(CoralHit, side, true); return true;
                case "enemy_1437_dsfull_2": Play(CrabHit, side, true); return true;
                default: return false;
            }
        }

        private void PlayPendingLinks()
        {
            if (_paused) return;
            for (int i = _links.Count - 1; i >= 0; --i)
            {
                var pending = _links[i];
                if (Time.time < pending.Due) continue;
                _links.RemoveAt(i);
                Play(pending.Sound, pending.Side, owner: pending.Owner);
            }
        }

        private void EndLink(int owner = 0)
        {
            for (int i = _links.Count - 1; i >= 0; --i)
                if (owner == 0 || _links[i].Owner == owner) _links.RemoveAt(i);
            if (owner == 0 || _evolutionEnd.Owner == owner) _evolutionEnd = default;
            foreach (var v in _voices)
                if ((v.Sound == LinkStart || v.Sound == Reborn) && (owner == 0 || v.Owner == owner))
                    v.FadeAt = Mathf.Min(v.FadeAt, Time.time);
        }

        private Voice Retrigger(Cue cue)
        {
            if (cue.MaxVoices == 0) return null;
            Voice oldest = null;
            int n = 0;
            foreach (Voice v in _voices)
            {
                if (v.Sound != cue || !v.Source.isPlaying) continue;
                if (oldest == null || v.Started < oldest.Started) oldest = v;
                n++;
            }
            return n >= cue.MaxVoices ? oldest : null;
        }
    }
}
