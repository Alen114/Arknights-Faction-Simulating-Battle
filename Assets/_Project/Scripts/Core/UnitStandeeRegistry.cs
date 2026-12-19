using System;
using UnityEngine;
using ArknightsPlinko.Data;

namespace ArknightsPlinko.Core
{
    /// <summary>
    /// 解耦桥接：允许 Visual.Spine38 在运行期向 Plinko / UI 注册透明底 Spine 3.8 静态待机立绘创建器，
    /// 保持 .asmdef 依赖严格无环。
    /// </summary>
    public static class UnitStandeeRegistry
    {
        public delegate GameObject StandeeCreator(Transform parent, UnitDefinitionSO unitDef, int layer, float targetHeight, int sortingOrder, bool faceLeft);

        public static StandeeCreator CreateStandee { get; private set; }

        public static void Register(StandeeCreator creator)
        {
            CreateStandee = creator;
        }
    }
}
