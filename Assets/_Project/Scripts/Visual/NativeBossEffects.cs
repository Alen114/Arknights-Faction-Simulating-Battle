using System.Collections.Generic;
using ArknightsPlinko.Battle;
using ArknightsPlinko.Data;
using UnityEngine;

namespace ArknightsPlinko.Visual
{
    public sealed partial class BattleScenePresenter
    {
        private const string KnightFx = "enemy_bldkgt_";
        private const string BladeFx = "enemy_bldbld_";
        private const string BindLoop = KnightFx + "skill_01_loop_01";

        private sealed class Burst
        {
            public GameObject Root;
            public float Remaining;
            public UnitViewEntry Owner;
            public string Bone;
            public Vector3 Offset;
        }

        private readonly Dictionary<string, GameObject> _bossFx = new Dictionary<string, GameObject>();
        private readonly List<Burst> _bursts = new List<Burst>();

        private GameObject CreateFx(string key, Transform parent, Vector3 world, float scale, int dir)
        {
            if (!_bossFx.TryGetValue(key, out var prefab)) return null;
            var go = Instantiate(prefab, parent, false);
            go.name = key;
            go.transform.position = world;
            go.transform.localRotation = dir < 0 ? Quaternion.Euler(0, 180, 0) : Quaternion.identity;
            go.transform.localScale = Vector3.one * scale;
            go.SetActive(true);
            return go;
        }

        private bool Flash(string key, Vector3 world, float seconds = 1.2f, float scale = 1.4f, int dir = 1,
            UnitViewEntry follow = null, string bone = null)
        {
            var go = CreateFx(key, transform, world, scale, dir);
            if (go == null) return false;
            var burst = new Burst { Root = go, Remaining = seconds, Owner = follow, Bone = bone };
            if (follow != null) burst.Offset = world - follow.LastWorldPos;
            _bursts.Add(burst);
            return true;
        }

        private void UpdateBursts(float dt)
        {
            for (int i = _bursts.Count - 1; i >= 0; --i)
            {
                var b = _bursts[i];
                var owner = b.Owner;
                if ((b.Remaining -= dt) <= 0 || owner != null && (owner.IsDying || owner.Visual.RootObject == null))
                {
                    SafeDestroy(b.Root);
                    _bursts.RemoveAt(i);
                    continue;
                }
                if (owner == null) continue;
                b.Root.transform.position = b.Bone != null && owner.Visual is ICombatVisual combat &&
                    combat.TryGetAnchor(b.Bone, out var world) ? world : owner.LastWorldPos + b.Offset;
            }
        }

        private void LoopFx(ref GameObject instance, UnitViewEntry entry, bool active, string key,
            float height = 0, float scale = 1.4f, int dir = 1)
        {
            if (!active)
            {
                if (instance != null) SafeDestroy(instance);
                instance = null;
            }
            else if (instance == null)
                instance = CreateFx(key, entry.Visual.RootObject.transform, entry.LastWorldPos + Vector3.up * height, scale, dir);
        }

        private bool NativeImpact(HitEffectKind kind, Vector3 world, int dir)
        {
            switch (kind)
            {
                case HitEffectKind.SkullSlam: return Flash("skulsr_attack_01_hit", world, 1f, 1.35f, dir);
                case HitEffectKind.BloodStrike: return Flash(KnightFx + "c1_attack_hit_01", world, 1f, 1.35f, dir);
                case HitEffectKind.BloodShot: return Flash(KnightFx + "c2_attack_hit_01", world, 1.2f, 1.35f, dir);
                case HitEffectKind.BloodBind: return Flash(KnightFx + "skill_01_hit_01", world, 1f, 0.85f, dir);
                default: return false;
            }
        }

        private void SyncBlade(UnitViewEntry e, BattleUnitState u)
        {
            int dir = -u.ForwardDirection;
            var pos = e.LastWorldPos;
            if (!e.BladeSeen && u.IsAlive)
            {
                e.BladeSeen = true;
                Flash(BladeFx + "born_01", pos, 1.4f, 1.15f, dir);
                if (u.Owner != null && u.Owner.SecondForm && _unitViews.TryGetValue(u.Owner.UnitId, out var source))
                {
                    KnightGlow(source, u.Owner, "c2_skill_02_", 1.5f);
                    Flash(KnightFx + "c2_skill_02_star_01", pos + Vector3.up * 0.7f, 1.3f);
                }
            }
            LoopFx(ref e.PrimaryFx, e, u.IsAlive, BladeFx + "move_01", 0.62f, 1f, dir);
            LoopFx(ref e.SecondaryFx, e, u.IsAlive, BladeFx + "move_02", 0.62f, 1f, dir);
            if (u.IsAlive || e.IsDying) return;
            Flash(BladeFx + (u.Absorbed ? "die_02" : "die_01"), pos, 1.3f, 1.1f, dir);
            if (u.Absorbed) Flash(BladeFx + "buff_01", pos + Vector3.up * 0.88f, 0.65f);
        }

        private void KnightGlow(UnitViewEntry e, BattleUnitState u, string prefix, float life)
        {
            int dir = u.ForwardDirection;
            Flash(KnightFx + prefix + "face_01", e.LastWorldPos + new Vector3(dir * 0.3f, 2.6f), life, 1.3f, dir, e, "B_Head");
            Flash(KnightFx + prefix + "weapon_01", e.LastWorldPos + new Vector3(dir, 1.5f), life, 1.3f, dir, e, "B_Weapon");
        }

        private void SyncRevival(UnitViewEntry e, BattleUnitState u)
        {
            Vector3 pos = e.LastWorldPos;
            int dir = u.ForwardDirection;
            LoopFx(ref e.PrimaryFx, e, u.Reviving, KnightFx + "reborn_loop_01", 0, 1.55f, dir);
            LoopFx(ref e.SecondaryFx, e, u.Reviving, KnightFx + "reborn_loop_02", 1f, 1.35f, dir);
            // A_Die_End_2 begins at 2.433 s. Align the intake and release with the form switch.
            float clipTime = u.Reviving ? u.PhaseTimer * (5f / u.RevivalDuration) : 0f;
            if (u.Reviving && clipTime >= 2.4333f && e.ReviveStep == 0)
            {
                e.ReviveStep = 1;
                Flash(KnightFx + "reborn_end_02_start_01", pos + Vector3.up * 0.88f, 1.6f, 0.58f, dir);
            }
            if (u.Reviving && clipTime >= 3.55f && e.ReviveStep == 1)
            {
                e.ReviveStep = 2;
                Flash(KnightFx + "reborn_end_02_start_02", pos, 1.65f, 1.55f, dir);
                KnightGlow(e, u, "reborn_end_02_", 2f);
            }
            if (u.SecondForm && e.LastPhase == UnitActionPhase.Reviving)
                Flash(KnightFx + "reborn_end_02_explosion_01", pos, 1.3f, 1.6f, dir);
        }

        private static Vector3 BindMuzzle(UnitViewEntry e, int dir)
        {
            if (e.Visual is ICombatVisual combat && combat.TryGetAnchor("muzzle", out var world) &&
                world.y > e.LastWorldPos.y + 0.75f) return world;
            return e.LastWorldPos + new Vector3(2.13f * dir, 2.34f);
        }

        private void SyncBindTrail(UnitViewEntry e, BattleUnitState u)
        {
            // The simulation resolves blood bind instantly at OnAttack. Send its visual in the final windup.
            const float flight = 0.22f;
            float left = u.WindupSeconds - u.PhaseTimer;
            if (u.Phase != UnitActionPhase.Windup || u.Mode != AttackMode.BloodBind || left > flight ||
                !_unitViews.TryGetValue(u.LockedTargetUnitId, out var target) || target.IsDying)
            {
                if (e.CastTrail != null) SafeDestroy(e.CastTrail);
                e.CastTrail = null;
                return;
            }
            var start = BindMuzzle(e, u.ForwardDirection);
            var end = target.LastWorldPos + Vector3.up;
            if (e.CastTrail == null)
                e.CastTrail = CreateFx(KnightFx + "skill_01_trail_01", e.Visual.RootObject.transform, start, 1f, 1);
            if (e.CastTrail == null) return;
            e.CastTrail.transform.position = Vector3.Lerp(start, end, 1f - left / flight);
            e.CastTrail.transform.rotation = Quaternion.Euler(0, 0, Mathf.Atan2(end.y - start.y, end.x - start.x) * Mathf.Rad2Deg);
        }

        private void SyncNativeBoss(UnitViewEntry e, BattleUnitState u)
        {
            int dir = u.ForwardDirection;
            Vector3 pos = e.LastWorldPos;
            if (u.IsSkull)
                LoopFx(ref e.PrimaryFx, e, u.CanFight && u.Enraged, "skulsr_buff_01_start", 0.4f, 1.55f, dir);
            if (u.IsKnight)
            {
                SyncBindTrail(e, u);
                SyncRevival(e, u);
            }
            if (!u.CanFight) return;
            bool windup = u.Phase == UnitActionPhase.Windup;
            bool strike = e.LastPhase == UnitActionPhase.Windup && u.Phase == UnitActionPhase.Cooldown;
            if (windup && u.AttackCycleId != e.LastAttackCycle)
            {
                if (u.IsKnight && (u.Mode == AttackMode.Normal || u.Mode == AttackMode.BloodShot))
                    Flash(KnightFx + (u.SecondForm ? "c2" : "c1") + "_attack_weapon_01",
                        pos + new Vector3(dir * 1.35f, 1.62f), 2.25f, 1.25f, dir, e, u.SecondForm ? "B_Weapon" : "A_Weapon");
                if (u.Mode == AttackMode.BloodBind)
                {
                    // Both hand effects include a ctrl offset of (0.793, 0.84) in their original hierarchy.
                    Flash(KnightFx + "skill_01_start_01", pos + new Vector3(0.82f * dir, 0.95f), 1.85f, 1.65f, dir, e);
                    Flash(KnightFx + "skill_01_start_02", pos + Vector3.up * 0.5f, 2f, 1.1f, dir, e);
                }
                else if (u.Mode == AttackMode.BloodShot)
                    Flash(KnightFx + "c2_attack_start_02", pos + Vector3.up * 0.5f, 1.55f, 1f, dir, e);
            }
            if (!strike) return;
            switch (u.Mode)
            {
                case AttackMode.Slam:
                    Flash("skulsr_attack_01_start", pos, 0.8f, 1.45f, dir);
                    Flash("skulsr_attack_01_end_l", pos + new Vector3(dir * 1.4f, 0.56f), 1f, 1.5f, dir);
                    Flash("skulsr_attack_01_end_r", pos + new Vector3(dir * 1.75f, 0.6f), 1f, 1.5f, dir);
                    break;
                case AttackMode.BloodBind:
                    Flash(KnightFx + "skill_01_start_03", BindMuzzle(e, dir) - new Vector3(0.793f * dir, 0.84f) * 1.65f,
                        1.25f, 1.65f, dir);
                    break;
                case AttackMode.Normal:
                case AttackMode.BloodShot:
                    if (u.IsKnight)
                        Flash(KnightFx + (u.SecondForm ? "c2" : "c1") + "_attack_start_01", pos, 0.6f, 1.65f, dir);
                    break;
            }
        }
    }
}
