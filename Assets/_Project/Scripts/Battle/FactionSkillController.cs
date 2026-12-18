using ArknightsPlinko.Core;
using ArknightsPlinko.Data;

namespace ArknightsPlinko.Battle
{
    public sealed class FactionSkillController
    {
        private readonly FactionSide _side;
        private readonly FactionSkillSO _skill;
        private readonly MatchEventBus _bus;

        public int CurrentCharge { get; private set; }
        public int RequiredCharge => _skill.ballsRequired;
        public float StackPercent { get; private set; }
        public bool IsActive { get; private set; }
        public float RemainingSeconds { get; private set; }
        public float AttackMultiplier { get; private set; } = 1f;
        public float MoveSpeedMultiplier { get; private set; } = 1f;

        public FactionSkillController(FactionSide side, FactionSkillSO skill, MatchEventBus bus)
        {
            _side = side;
            _skill = skill;
            _bus = bus;
            PublishState();
        }

        public void AddSkillBall()
        {
            StackPercent += _skill.stackPercentPerBall;
            CurrentCharge += 1;

            if (CurrentCharge >= _skill.ballsRequired)
            {
                CurrentCharge = 0;
                FactionSkillActivationResult result = _skill.EvaluateActivation(StackPercent);
                IsActive = true;
                RemainingSeconds = result.DurationSeconds;
                AttackMultiplier = result.AttackMultiplier;
                MoveSpeedMultiplier = result.MoveSpeedMultiplier;
            }

            PublishState();
        }

        public void Tick(float dt)
        {
            if (!IsActive) return;

            RemainingSeconds -= dt;
            if (RemainingSeconds <= 0f)
            {
                IsActive = false;
                RemainingSeconds = 0f;
                AttackMultiplier = 1f;
                MoveSpeedMultiplier = 1f;
            }

            PublishState();
        }

        private void PublishState()
        {
            _bus.Publish(new FactionSkillStateChangedEvent(
                _side,
                CurrentCharge,
                _skill.ballsRequired,
                StackPercent,
                IsActive,
                RemainingSeconds));
        }
    }
}
