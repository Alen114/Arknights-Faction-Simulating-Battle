using ArknightsPlinko.Core;
using ArknightsPlinko.Data;

namespace ArknightsPlinko.Battle
{
    public sealed class FactionSkillController
    {
        private readonly FactionSide _side;
        private readonly FactionSkillSO _skill;
        private readonly MatchEventBus _bus;

        internal FactionSkillSO Definition => _skill;
        internal event System.Action<FactionSide> Requested;
        public FactionSkillKind Kind => _skill.kind;
        public bool IsStealthActive => IsActive && Kind == FactionSkillKind.Stealth;
        public float AttackSpeed => IsActive && Kind == FactionSkillKind.Sponsorship ? _skill.sponsorAttackSpeed : 1f;
        internal float RevealRange => _skill.stealthRevealRange;
        internal float RevealSeconds => _skill.stealthRevealSeconds;
        public event System.Action<FactionSide, UnitDefinitionSO> DroneRequested;
        public int CurrentCharge { get; private set; }
        public int RequiredCharge => _skill.ballsRequired;
        private int _divisionPulses;
        private float _stackPercent;
        // Compute from the number of completed pulses, so edits and replay never accumulate
        // rounding errors at 100%, 200%, etc. During Requested this is the current roll.
        public float StackPercent => _skill is SalviaSkillSO sea
            ? sea.divisionChance * 100f + _divisionPulses * (sea.divisionGrowth * 100f)
            : _stackPercent;
        public int RelicLevel { get; private set; }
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
            if (Kind == FactionSkillKind.RelicAmplification)
            {
                if (RelicLevel == InvitationSkillSO.MaxRelicLevel) return;
                if (++CurrentCharge >= RequiredCharge)
                {
                    RelicLevel++;
                    CurrentCharge = RelicLevel == InvitationSkillSO.MaxRelicLevel ? RequiredCharge : 0;
                    _stackPercent = RelicLevel * 25f;
                    if (RelicLevel > 4) Requested?.Invoke(_side);
                }
                PublishState();
                return;
            }
            if (Kind == FactionSkillKind.StatBuff) _stackPercent += _skill.stackPercentPerBall;
            CurrentCharge += 1;

            if (CurrentCharge >= _skill.ballsRequired)
            {
                CurrentCharge = 0;
                if (Kind == FactionSkillKind.BurningReeds || Kind == FactionSkillKind.BloodDebt ||
                    Kind == FactionSkillKind.Division)
                {
                    Requested?.Invoke(_side);
                    if (Kind == FactionSkillKind.Division) _divisionPulses++;
                    PublishState();
                    return;
                }
                if (Kind == FactionSkillKind.Sponsorship)
                {
                    DroneRequested?.Invoke(_side, _skill.sponsorDrone);
                    PublishState();
                    return;
                }
                FactionSkillActivationResult result = Kind == FactionSkillKind.StatBuff
                    ? _skill.EvaluateActivation(StackPercent)
                    : new FactionSkillActivationResult(_skill.baseDurationSeconds, 1f, 1f);
                IsActive = true;
                RemainingSeconds = result.DurationSeconds;
                AttackMultiplier = result.AttackMultiplier;
                MoveSpeedMultiplier = result.MoveSpeedMultiplier;
            }

            PublishState();
        }

        internal void SetWindow(float seconds)
        {
            RemainingSeconds = seconds;
            IsActive = seconds > 0f;
            PublishState();
        }

        internal void ApplyTuning(FactionSkillSO previous)
        {
            if (previous.ballsRequired == RequiredCharge)
            {
                if (Kind == FactionSkillKind.Division) PublishState();
                return;
            }
            // Keep every unlocked tier. Rounding down prevents a cost edit triggering the ability.
            CurrentCharge = RelicLevel == InvitationSkillSO.MaxRelicLevel ? RequiredCharge :
                (int)((long)CurrentCharge * RequiredCharge / previous.ballsRequired);
            PublishState();
        }

        internal void ReceiveSponsorship()
        {
            if (Kind != FactionSkillKind.Sponsorship) return;
            IsActive = true;
            RemainingSeconds = _skill.baseDurationSeconds;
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
