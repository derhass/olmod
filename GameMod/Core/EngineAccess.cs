using System;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;

namespace GameMod.Core
{
    static class EngineAccess
    {
        public static Func<T, F> Getter<T, F>(string field)
        {
            var info = Field(typeof(T), field);
            var method = new DynamicMethod("get_" + field, typeof(F), new[] { typeof(T) }, typeof(T), true);
            var il = method.GetILGenerator();
            il.Emit(OpCodes.Ldarg_0);
            il.Emit(OpCodes.Ldfld, info);
            il.Emit(OpCodes.Ret);
            return (Func<T, F>)method.CreateDelegate(typeof(Func<T, F>));
        }

        public static Action<T, F> Setter<T, F>(string field)
        {
            var info = Field(typeof(T), field);
            var method = new DynamicMethod("set_" + field, null, new[] { typeof(T), typeof(F) }, typeof(T), true);
            var il = method.GetILGenerator();
            il.Emit(OpCodes.Ldarg_0);
            il.Emit(OpCodes.Ldarg_1);
            il.Emit(OpCodes.Stfld, info);
            il.Emit(OpCodes.Ret);
            return (Action<T, F>)method.CreateDelegate(typeof(Action<T, F>));
        }

        public static Func<F> StaticGetter<F>(Type type, string field)
        {
            var info = Field(type, field);
            var method = new DynamicMethod("get_" + field, typeof(F), Type.EmptyTypes, type, true);
            var il = method.GetILGenerator();
            il.Emit(OpCodes.Ldsfld, info);
            il.Emit(OpCodes.Ret);
            return (Func<F>)method.CreateDelegate(typeof(Func<F>));
        }

        public static Action<F> StaticSetter<F>(Type type, string field)
        {
            var info = Field(type, field);
            var method = new DynamicMethod("set_" + field, null, new[] { typeof(F) }, type, true);
            var il = method.GetILGenerator();
            il.Emit(OpCodes.Ldarg_0);
            il.Emit(OpCodes.Stsfld, info);
            il.Emit(OpCodes.Ret);
            return (Action<F>)method.CreateDelegate(typeof(Action<F>));
        }

        public static D Method<D>(Type type, string name, Type[] parameters = null) where D : class
        {
            var info = AccessTools.Method(type, name, parameters);
            if (info == null)
                throw new MissingMethodException(type.FullName, name);
            return (D)(object)Delegate.CreateDelegate(typeof(D), info);
        }

        static FieldInfo Field(Type type, string name)
        {
            var info = AccessTools.Field(type, name);
            if (info == null)
                throw new MissingFieldException(type.FullName, name);
            return info;
        }
    }
}
