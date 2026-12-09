using System.CodeDom;
using Microsoft.CSharp;


namespace ClownFish.Base.Reflection;

/// <summary>
/// 包含一些与类型相关的扩展方法
/// </summary>
public static class TypeExtensionsCF
{
    /// <summary>
    /// 判断指定的类型是不是常见的值类型，范围：int, long, float, double, DateTime, TimeSpan，Guid，decimal，Enum
    /// </summary>
    /// <param name="t"></param>
    /// <returns></returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static bool IsSimpleValueType(this Type t)
    {
        return t.IsPrimitive
            || t == typeof(DateTime)
            || t == typeof(TimeSpan)
            || t == typeof(Guid)
            || t == typeof(decimal)
            || t.IsEnum;
    }


    /// <summary>
    /// 如果是可空类型则返回对应的值类型（比如：int? 最后将得到int），否则返回 null
    /// </summary>
    /// <param name="type"></param>
    /// <returns></returns>
    public static Type TryGetNullableUnderlyingType(this Type type)
    {
        if( type.IsNullableType() )
            // https://learn.microsoft.com/zh-cn/dotnet/core/compatibility/core-libraries/11/nullable-getunderlyingtype-throws
            return Nullable.GetUnderlyingType(type);
        else
            return null;
    }



    /// <summary>
    /// 如果是可空类型则返回对应的值类型（比如：int? 最后将得到int），否则返回原类型
    /// </summary>
    /// <param name="type"></param>
    /// <returns></returns>
    public static Type GetRealType(this Type type)
    {
        if( type.IsNullableType() )
            // https://learn.microsoft.com/zh-cn/dotnet/core/compatibility/core-libraries/11/nullable-getunderlyingtype-throws
            return Nullable.GetUnderlyingType(type);
        else
            return type;
    }

    /// <summary>
    /// 判断指定的类型是不是可空类型
    /// </summary>
    /// <param name="type"></param>
    /// <returns></returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static bool IsNullableType(this Type type)
    {
        if( type.IsGenericType
            && type.IsGenericTypeDefinition == false
            && type.GetGenericTypeDefinition() == typeof(Nullable<>) )
            return true;

        return false;
    }

    /// <summary>
    /// 判断指定的类型是不是 可空的枚举 类型
    /// </summary>
    /// <param name="type"></param>
    /// <returns></returns>
    public static bool IsNullableEnum(this Type type)
    {
        if( type.IsNullableType() && Nullable.GetUnderlyingType(type).IsEnum )
            return true;

        return false;
    }



    /// <summary>
    /// 判断二个类型是不是兼容（可转换）的
    /// </summary>
    /// <param name="t">要测试的类型</param>
    /// <param name="convertToType">需要转换的类型（基类或者接口类型）</param>
    /// <returns></returns>
    public static bool IsCompatible(this Type t, Type convertToType)
    {
        if( t == convertToType )
            return true;

        if( convertToType.IsInterface )
            return convertToType.IsAssignableFrom(t);
        else
            return t.IsSubclassOf(convertToType);
    }


    /// <summary>
    /// 获取一个类型的完整的名称，包含程序集名称，返回的结果可用于调用 Type.GetType(...)
    /// </summary>
    /// <param name="type"></param>
    /// <returns></returns>
    public static string GetFullName(this Type type)
    {
        if( type == null )
            throw new ArgumentNullException(nameof(type));

        return $"{type.FullName}, {type.Assembly.GetName().Name}";
    }


    /// <summary>
    /// 获取类型的C#代码文本
    /// </summary>
    /// <param name="type"></param>
    /// <returns></returns>
    internal static string GetTypeCodeText(this Type type)
    {
        if( type == null )
            throw new ArgumentNullException(nameof(type));

        if( type.IsGenericType ) {
            string genericTypeName = type.GetGenericTypeDefinition().FullName;
            genericTypeName = genericTypeName.Substring(0, genericTypeName.IndexOf('`'));
            Type[] genericArgs = type.GetGenericArguments();
            string argsText = string.Join(", ", genericArgs.Select(t => GetTypeCodeText(t)));
            return $"{genericTypeName}<{argsText}>";
        }
        else if( type.IsArray ) {
            return GetTypeCodeText(type.GetElementType()) + "[]";
        }
        else {
            return type.FullName;
        }
    }


    //internal static string GetTypeCodeText(this Type type)
    //{
    //    if( type == null )
    //        throw new ArgumentNullException(nameof(type));

    //    using( CSharpCodeProvider csharpProvider = new CSharpCodeProvider() ) {
    //        CodeTypeReference typeReference = new CodeTypeReference(type);
    //        return csharpProvider.GetTypeOutput(typeReference);
    //    }
    //}

    /// <summary>
    /// 获取一个封闭泛型的类型参数
    /// </summary>
    /// <param name="type">一个具体的封装泛型类型</param>
    /// <param name="baseTypeDefinition">泛型定义</param>
    /// <returns>泛型的类型参数</returns>
    public static Type GetArgumentType(this Type type, Type baseTypeDefinition)
    {
        if( type == null )
            throw new ArgumentNullException("type");

        if( baseTypeDefinition == null )
            throw new ArgumentNullException("baseTypeDefinition");

        if( baseTypeDefinition.IsGenericTypeDefinition == false )
            throw new ArgumentException("参数必须是一个泛型定义。", "baseTypeDefinition");


        if( type.IsGenericType && type.GetGenericTypeDefinition() == baseTypeDefinition )
            return type.GetGenericArguments()[0];


        return null;
    }

    /// <summary>
    /// 判断类型是否存在公开无参的构造方法，等效于泛型约束中的 new()
    /// </summary>
    /// <param name="type"></param>
    /// <returns></returns>
    [RequiresUnreferencedCode("This method uses reflection, incompatible with trimming.")]
    public static bool CanNew(this Type type)
    {
        if( type == null )
            throw new ArgumentNullException(nameof(type));

        if( type.IsAbstract )
            return false;

        ConstructorInfo ctor = type.GetConstructor(BindingFlags.Public | BindingFlags.Instance, null, Type.EmptyTypes, null);
        return ctor != null;
    }


    /// <summary>
    /// 获取类型的实例方法信息
    /// </summary>
    /// <param name="type"></param>
    /// <param name="name"></param>
    /// <returns></returns>
    [RequiresUnreferencedCode("This method uses reflection, incompatible with trimming.")]
    public static MethodInfo GetInstanceMethod(this Type type, string name)
    {
        if( type == null )
            throw new ArgumentNullException(nameof(type));
        if( name.IsNullOrEmpty() )
            throw new ArgumentNullException(nameof(name));

        return type.GetMethod(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
    }


    /// <summary>
    /// 获取类型的实例方法信息
    /// </summary>
    /// <param name="type"></param>
    /// <param name="name"></param>
    /// <returns></returns>
    [RequiresUnreferencedCode("This method uses reflection, incompatible with trimming.")]
    public static MethodInfo GetStaticMethod(this Type type, string name)
    {
        if( type == null )
            throw new ArgumentNullException(nameof(type));
        if( name.IsNullOrEmpty() )
            throw new ArgumentNullException(nameof(name));

        return type.GetMethod(name, BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
    }


    /// <summary>
    /// 检查本地配置，判断某个模块是否启用。如果不指定，默认返回true
    /// </summary>
    /// <param name="moduleType"></param>
    /// <returns></returns>
    public static bool ModuleIsEnable(this Type moduleType)
    {
        if( moduleType == null )
            throw new ArgumentNullException(nameof(moduleType));

        string configName = moduleType.FullName.Replace('.', '_') + "_Enable";
        return LocalSettings.GetBool(configName, 1);
    }


    /// <summary>
    /// 判断某个类型是不是可用于反序列化。
    /// </summary>
    /// <param name="type"></param>
    /// <returns></returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static bool IsSuitableDeserialize(this Type type)
    {
        if( type.IsPrimitive || type.IsEnum || type.IsValueType || type == typeof(string) || type == typeof(object) )
            return false;

        return true;
    }

}
