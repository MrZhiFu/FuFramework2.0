using FuFramework.Foundation.Logger;

// ReSharper disable once CheckNamespace
namespace FuFramework.Apps;

/// <summary>
/// 让 MongoDB 可以保存以物品编号等非字符串为键的字典。
/// </summary>
public class DictionaryRepresentationConvention : ConventionBase, IMemberMapConvention
{
	/// <summary>
	/// 写入 BSON 时字典采用的表示方式。
	/// </summary>
	private readonly DictionaryRepresentation m_dictionaryRepresentation;

	/// <summary>
	/// 指定字典键值对在 BSON 中的存放方式。
	/// </summary>
	/// <param name="dictionaryRepresentation">默认写成文档数组，每个元素保存一对键和值。</param>
	public DictionaryRepresentationConvention(DictionaryRepresentation dictionaryRepresentation = DictionaryRepresentation.ArrayOfDocuments)
	{
		m_dictionaryRepresentation = dictionaryRepresentation;
	}

	/// <summary>
	/// 只为支持切换字典表示方式的成员更换序列化器。
	/// </summary>
	/// <param name="memberMap">当前实体字段或属性的 BSON 映射。</param>
	public void Apply(BsonMemberMap memberMap)
	{
		var serializer = memberMap.GetSerializer();
		if (serializer is IDictionaryRepresentationConfigurable dictionaryRepresentationConfigurable)
		{
			var reconfiguredSerializer = dictionaryRepresentationConfigurable.WithDictionaryRepresentation(m_dictionaryRepresentation);
			memberMap.SetSerializer(reconfiguredSerializer);
		}
	}
}

/// <summary>
/// 写入存档时跳过空列表和空字典，空引用仍交由原有 BSON 规则处理。
/// </summary>
public class EmptyContainerSerializeMethodConvention : ConventionBase, IMemberMapConvention
{
	/// <summary>
	/// 为支持的三种集合声明设置写入条件，避免保存时逐个查找计数属性。
	/// </summary>
	/// <param name="memberMap">当前实体字段或属性的 BSON 映射。</param>
	public void Apply(BsonMemberMap memberMap)
	{
		if (!memberMap.MemberType.IsGenericType) return;

		var definition = memberMap.MemberType.GetGenericTypeDefinition();
		if (definition == typeof(List<>) || definition == typeof(ConcurrentDictionary<,>) || definition == typeof(Dictionary<,>))
		{
			memberMap.SetShouldSerializeMethod(owner => memberMap.Getter(owner) is not ICollection { Count: 0 });
		}
	}
}

/// <summary>
/// 统一配置 MongoDB 存档的集合表示方式和旧字段兼容规则。
/// </summary>
public static class BsonClassMapHelper
{
	/// <summary>
	/// 在注册实体类型前设置字典格式和空集合写入条件。
	/// </summary>
	public static void SetConvention()
	{
		ConventionRegistry.Register(nameof(DictionaryRepresentationConvention),
									new ConventionPack { new DictionaryRepresentationConvention(), }, _ => true);

		ConventionRegistry.Register(nameof(EmptyContainerSerializeMethodConvention),
									new ConventionPack { new EmptyContainerSerializeMethodConvention(), }, _ => true);
	}

	/// <summary>
	/// 逐个注册程序集中尚未映射的类型，单个失败时记录错误并继续。
	/// </summary>
	/// <param name="assembly">包含待注册类型的业务程序集。</param>
	public static void RegisterAllClass(Assembly assembly)
	{
		var types = assembly.GetTypes();
		foreach (var t in types)
		{
			try
			{
				if (!BsonClassMap.IsClassMapRegistered(t))
				{
					RegisterClass(t);
				}
			}
			catch (Exception e)
			{
				LogHelper.Error(e);
			}
		}
	}

	/// <summary>
	/// 注册实体及其派生类的映射，读取旧数据时忽略额外字段。
	/// </summary>
	/// <param name="t">尚未注册的实体类型。</param>
	public static void RegisterClass(Type t)
	{
		var bsonClassMap = new BsonClassMap(t);
		bsonClassMap.AutoMap();
		bsonClassMap.SetIgnoreExtraElements(true);
		bsonClassMap.SetIgnoreExtraElementsIsInherited(true);
		BsonClassMap.RegisterClassMap(bsonClassMap);
	}
}
