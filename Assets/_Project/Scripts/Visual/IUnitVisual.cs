using UnityEngine;
using ArknightsPlinko.Data;

namespace ArknightsPlinko.Visual
{
    public interface IScalableUnitVisual
    {
        // Scale the model in place. The root remains the ground pivot for UI and effects.
        void SetVisualScale(float scale);
    }

    public interface IEpisodeThreeVisual
    {
        void PlayAction(Battle.EpisodeThreeCue cue);
    }

    public interface ICombatVisual
    {
        void SyncCombat(Battle.BattleUnitState unit);
        bool TryGetAnchor(string name, out Vector3 world);
    }

    public interface IUnitVisual
    {
        GameObject RootObject { get; }
        float DieClipDuration { get; }
        void Initialize(UnitDefinitionSO def, FactionSide side);
        void SetFacing(int direction);
        void PlayMove();
        void PlayIdle();
        void PlayAttack(float attackDuration);
        void PlayDie();
        void SetDeathVisualProgress(float darken, float dissolve, float fadeAlpha);
        void SetBuffHighlight(bool active);
        void TriggerHitReact(int hitDirection, bool isHeavyHit);
        void SetWorldPosition(float x, float yOffset);
        bool TryGetImpactTimeOffset(out float seconds);
    }
}
