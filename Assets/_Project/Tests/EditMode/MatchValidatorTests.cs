using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using ArknightsPlinko.Core;
using ArknightsPlinko.Data;

namespace ArknightsPlinko.Tests.EditMode
{
    public class MatchValidatorTests
    {
        private readonly List<Object> _createdObjects = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            for (int i = 0; i < _createdObjects.Count; i++)
            {
                if (_createdObjects[i] != null)
                {
                    Object.DestroyImmediate(_createdObjects[i]);
                }
            }
            _createdObjects.Clear();
        }

        [Test]
        public void Validate_ValidSetup_ReturnsTrueWithNoErrors()
        {
            MatchSetupSO setup = CreateValidMatchSetup();

            bool isValid = MatchValidator.Validate(setup, out List<string> errors);

            Assert.IsTrue(isValid, string.Join("\n", errors));
            Assert.AreEqual(0, errors.Count);
        }

        [Test]
        public void Validate_NullFactionOrWrongRosterLength_ReturnsFalseWithChineseErrors()
        {
            MatchSetupSO setup = CreateValidMatchSetup();
            setup.leftFaction.roster = new UnitDefinitionSO[3];

            bool isValid = MatchValidator.Validate(setup, out List<string> errors);

            Assert.IsFalse(isValid);
            Assert.IsTrue(errors.Count > 0);
        }

        [Test]
        public void Validate_NonPositiveUnitHpOrInvalidAttackInterval_ReturnsFalse()
        {
            MatchSetupSO setup = CreateValidMatchSetup();
            setup.rightFaction.roster[0].maxHp = 0f;
            setup.rightFaction.roster[1].attackInterval = 0.05f;

            bool isValid = MatchValidator.Validate(setup, out List<string> errors);

            Assert.IsFalse(isValid);
            Assert.GreaterOrEqual(errors.Count, 2);
        }

        private MatchSetupSO CreateValidMatchSetup()
        {
            MatchSetupSO setup = Track(ScriptableObject.CreateInstance<MatchSetupSO>());
            setup.leftFaction = CreateValidFaction("left", Color.green);
            setup.rightFaction = CreateValidFaction("right", Color.yellow);
            setup.plinkoConfig = Track(ScriptableObject.CreateInstance<PlinkoBoardConfigSO>());
            setup.laneLength = 40f;
            setup.maxUnitsPerSide = 120;
            return setup;
        }

        private FactionDefinitionSO CreateValidFaction(string id, Color color)
        {
            FactionDefinitionSO faction = Track(ScriptableObject.CreateInstance<FactionDefinitionSO>());
            faction.factionId = id;
            faction.factionName = id;
            faction.themeColor = color;
            faction.baseMaxHp = 2500f;
            faction.factionSkill = Track(ScriptableObject.CreateInstance<StatBuffFactionSkillSO>());
            faction.roster = new UnitDefinitionSO[4];

            for (int i = 0; i < 4; i++)
            {
                UnitDefinitionSO unit = Track(ScriptableObject.CreateInstance<UnitDefinitionSO>());
                unit.unitId = id + "_t" + (i + 1);
                unit.displayName = unit.unitId;
                unit.tier = i + 1;
                unit.archetype = (UnitArchetype)i;
                unit.plinkoBallCost = i == 0 ? 1 : i == 1 ? 2 : i == 2 ? 7 : 15;
                unit.unlockAtSeconds = i < 2 ? 0f : i == 2 ? 120f : 180f;
                unit.maxHp = 200f * (i + 1);
                unit.attackDamage = 30f * (i + 1);
                unit.attackInterval = 2f;
                unit.attackWindupRatio = 0.4f;
                unit.attackRange = i == 1 ? 7.5f : 1.5f;
                unit.maxTargets = i >= 2 ? 3 : 1;
                unit.moveSpeed = 1.5f;
                unit.visualScale = 1f;
                faction.roster[i] = unit;
            }

            return faction;
        }

        private T Track<T>(T obj) where T : Object
        {
            _createdObjects.Add(obj);
            return obj;
        }
    }
}
