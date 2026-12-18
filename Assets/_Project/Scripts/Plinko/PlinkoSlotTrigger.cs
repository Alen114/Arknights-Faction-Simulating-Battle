using System;
using UnityEngine;
using ArknightsPlinko.Data;

namespace ArknightsPlinko.Plinko
{
    [RequireComponent(typeof(BoxCollider2D))]
    public sealed class PlinkoSlotTrigger : MonoBehaviour
    {
        public bool IsUpperSlot { get; private set; }
        public PlinkoSlotType UpperSlotType { get; private set; }
        public int UnitSlotIndex { get; private set; }

        private Action<PlinkoSlotTrigger, PlinkoBallAgent> _onBallEntered;

        public void ConfigureUpper(PlinkoSlotType slotType, Action<PlinkoSlotTrigger, PlinkoBallAgent> callback)
        {
            IsUpperSlot = true;
            UpperSlotType = slotType;
            UnitSlotIndex = -1;
            _onBallEntered = callback;
        }

        public void ConfigureLower(int unitSlotIndex, Action<PlinkoSlotTrigger, PlinkoBallAgent> callback)
        {
            IsUpperSlot = false;
            UnitSlotIndex = unitSlotIndex;
            _onBallEntered = callback;
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            PlinkoBallAgent ball = other.GetComponent<PlinkoBallAgent>();
            if (ball == null || !ball.IsActive || ball.IsUpperBoard != IsUpperSlot) return;
            _onBallEntered?.Invoke(this, ball);
        }
    }
}
