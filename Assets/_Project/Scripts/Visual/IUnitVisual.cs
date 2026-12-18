using UnityEngine;
using ArknightsPlinko.Data;

namespace ArknightsPlinko.Visual
{
    public interface IUnitVisual
    {
        GameObject RootObject { get; }
        void Initialize(UnitDefinitionSO def, FactionSide side);
        void SetFacing(int direction);
        void PlayMove();
        void PlayIdle();
        void PlayAttack(float attackDuration);
        void PlayDie();
        void SetBuffHighlight(bool active);
        void SetWorldPosition(float x, float yOffset);
        bool TryGetImpactTimeOffset(out float seconds);
    }
}
