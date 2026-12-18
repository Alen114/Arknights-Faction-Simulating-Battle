using NUnit.Framework;
using UnityEngine;
using ArknightsPlinko.Core;
using ArknightsPlinko.Data;

namespace ArknightsPlinko.Tests.EditMode
{
    public class CoreInfrastructureTests
    {
        [TearDown]
        public void TearDown()
        {
            TimeScaleController.ResetGlobalTime();
        }

        [Test]
        public void EventBus_PublishDeliversToSubscribersAndStopsAfterUnsubscribe()
        {
            MatchEventBus bus = new MatchEventBus();
            int count = 0;
            FactionSide lastSide = FactionSide.Right;

            void Handler(SkillBallScoredEvent evt)
            {
                count++;
                lastSide = evt.Side;
            }

            bus.Subscribe<SkillBallScoredEvent>(Handler);
            bus.Publish(new SkillBallScoredEvent(FactionSide.Left));
            Assert.AreEqual(1, count);
            Assert.AreEqual(FactionSide.Left, lastSide);

            bus.Unsubscribe<SkillBallScoredEvent>(Handler);
            bus.Publish(new SkillBallScoredEvent(FactionSide.Right));
            Assert.AreEqual(1, count);
        }

        [Test]
        public void TimeScaleController_FourXSpeedKeepsFixedDeltaTimeConstantAndScalesMaxDelta()
        {
            TimeScaleController controller = new TimeScaleController();
            controller.SetScale(4f);

            Assert.AreEqual(4f, controller.CurrentScale, 0.0001f);
            Assert.AreEqual(4f, Time.timeScale, 0.0001f);
            Assert.AreEqual(0.02f, Time.fixedDeltaTime, 0.0001f);
            Assert.AreEqual(0.24f, Time.maximumDeltaTime, 0.0001f);

            controller.SetScale(0f);
            Assert.AreEqual(0f, Time.timeScale, 0.0001f);
            Assert.AreEqual(0.02f, Time.fixedDeltaTime, 0.0001f);
        }

        [Test]
        public void DeterministicRng_SameSeedProducesIdenticalSequence()
        {
            DeterministicRng a = new DeterministicRng(12345);
            DeterministicRng b = new DeterministicRng(12345);

            for (int i = 0; i < 16; i++)
            {
                Assert.AreEqual(a.NextFloat(-1f, 1f), b.NextFloat(-1f, 1f), 0.00001f);
            }
        }
    }
}
