using System;
using System.Collections.Generic;

namespace ArknightsPlinko.Editor.Spine38
{
    public readonly struct SpineAnimationSelection
    {
        public readonly string Idle;
        public readonly string Move;
        public readonly string Attack;
        public readonly string Die;

        public SpineAnimationSelection(string idle, string move, string attack, string die)
        {
            Idle = idle ?? string.Empty;
            Move = move ?? string.Empty;
            Attack = attack ?? string.Empty;
            Die = die ?? string.Empty;
        }
    }

    public static class SpineAnimationNameMatcher
    {
        private static readonly string[] IdleExact = { "Idle", "Idle_Loop", "Idle_1", "Idle1", "Idle_A", "Default", "Default_1", "Default1", "Relax" };
        private static readonly string[] MoveExact = { "Move", "Move_Loop", "Move_1", "Move1", "Move_A", "Run_Loop", "Run", "Walk_Loop", "Walk" };
        private static readonly string[] AttackExact = { "Attack", "Attack_1", "Attack1", "Attack_Loop", "Attack_A", "Attack_11", "Combat", "Skill", "Skill_1" };
        private static readonly string[] DieExact = { "Die", "Die_1", "Die1", "Die_2", "Die2", "Die_A", "Dead", "Death" };

        private static readonly string[] TransitionExcludes = { "Begin", "End", "Start", "Down", "Up" };
        private static readonly string[] AttackExcludes = { "Begin", "End", "Start", "Pre", "Post" };
        private static readonly string[] DieExcludes = { "Start", "Begin", "Loop" };

        public static SpineAnimationSelection Resolve(IReadOnlyList<string> animationNames)
        {
            if (animationNames == null || animationNames.Count == 0)
            {
                return new SpineAnimationSelection(string.Empty, string.Empty, string.Empty, string.Empty);
            }

            string idle = MatchIdle(animationNames);
            string move = MatchMove(animationNames, idle);
            string attack = MatchAttack(animationNames, idle);
            string die = MatchDie(animationNames);
            return new SpineAnimationSelection(idle, move, attack, die);
        }

        private static string MatchIdle(IReadOnlyList<string> names)
        {
            string hit = FindExact(names, IdleExact);
            if (!string.IsNullOrEmpty(hit)) return hit;

            hit = FindByPrefix(names, new[] { "Idle" }, TransitionExcludes, preferLoop: true);
            if (!string.IsNullOrEmpty(hit)) return hit;

            hit = FindByContains(names, new[] { "Idle" }, TransitionExcludes);
            if (!string.IsNullOrEmpty(hit)) return hit;

            hit = FindByPrefix(names, new[] { "Default" }, TransitionExcludes, preferLoop: false);
            if (!string.IsNullOrEmpty(hit)) return hit;

            return names[0] ?? string.Empty;
        }

        private static string MatchMove(IReadOnlyList<string> names, string fallback)
        {
            string hit = FindExact(names, MoveExact);
            if (!string.IsNullOrEmpty(hit)) return hit;

            hit = FindByPrefix(names, new[] { "Move", "Run", "Walk" }, TransitionExcludes, preferLoop: true);
            if (!string.IsNullOrEmpty(hit)) return hit;

            hit = FindByContains(names, new[] { "Move", "Run", "Walk" }, TransitionExcludes);
            if (!string.IsNullOrEmpty(hit)) return hit;

            return fallback;
        }

        private static string MatchAttack(IReadOnlyList<string> names, string fallback)
        {
            string hit = FindExact(names, AttackExact);
            if (!string.IsNullOrEmpty(hit)) return hit;

            hit = FindByPrefix(names, new[] { "Attack" }, AttackExcludes, preferLoop: false);
            if (!string.IsNullOrEmpty(hit)) return hit;

            hit = FindByContains(names, new[] { "Attack" }, AttackExcludes);
            if (!string.IsNullOrEmpty(hit)) return hit;

            hit = FindByPrefix(names, new[] { "Skill", "Combat" }, AttackExcludes, preferLoop: false);
            if (!string.IsNullOrEmpty(hit)) return hit;

            return fallback;
        }

        private static string MatchDie(IReadOnlyList<string> names)
        {
            string hit = FindExact(names, DieExact);
            if (!string.IsNullOrEmpty(hit)) return hit;

            hit = FindByPrefix(names, new[] { "Die", "Dead", "Death" }, DieExcludes, preferLoop: false);
            if (!string.IsNullOrEmpty(hit)) return hit;

            hit = FindByContains(names, new[] { "Die", "Dead", "Death" }, new[] { "Loop" });
            return hit ?? string.Empty;
        }

        private static string FindExact(IReadOnlyList<string> names, string[] candidates)
        {
            for (int c = 0; c < candidates.Length; c++)
            {
                string target = candidates[c];
                for (int i = 0; i < names.Count; i++)
                {
                    if (string.Equals(names[i], target, StringComparison.OrdinalIgnoreCase))
                    {
                        return names[i];
                    }
                }
            }
            return string.Empty;
        }

        private static string FindByPrefix(IReadOnlyList<string> names, string[] prefixes, string[] excludes, bool preferLoop)
        {
            string best = string.Empty;
            for (int p = 0; p < prefixes.Length; p++)
            {
                string prefix = prefixes[p];
                for (int i = 0; i < names.Count; i++)
                {
                    string n = names[i];
                    if (string.IsNullOrEmpty(n)) continue;
                    if (!n.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) continue;
                    if (ContainsAny(n, excludes)) continue;

                    if (preferLoop && n.IndexOf("Loop", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        return n;
                    }
                    if (string.IsNullOrEmpty(best))
                    {
                        best = n;
                    }
                }
                if (!string.IsNullOrEmpty(best)) return best;
            }
            return string.Empty;
        }

        private static string FindByContains(IReadOnlyList<string> names, string[] tokens, string[] excludes)
        {
            for (int t = 0; t < tokens.Length; t++)
            {
                string token = tokens[t];
                for (int i = 0; i < names.Count; i++)
                {
                    string n = names[i];
                    if (string.IsNullOrEmpty(n)) continue;
                    if (n.IndexOf(token, StringComparison.OrdinalIgnoreCase) < 0) continue;
                    if (ContainsAny(n, excludes)) continue;
                    return n;
                }
            }
            return string.Empty;
        }

        private static bool ContainsAny(string text, string[] forbidden)
        {
            for (int i = 0; i < forbidden.Length; i++)
            {
                if (text.IndexOf(forbidden[i], StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return true;
                }
            }
            return false;
        }
    }
}
