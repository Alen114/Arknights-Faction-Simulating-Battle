using UnityEngine;

namespace ArknightsPlinko.Data
{
    /// <summary>
    /// Phase 2 扩展基类：用于挂载阵营专属被动/光环/召唤特性，MVP 阶段保留为空扩展点。
    /// </summary>
    public abstract class UnitTraitSO : ScriptableObject
    {
        public string traitId = string.Empty;
        [TextArea] public string description = string.Empty;
    }
}
