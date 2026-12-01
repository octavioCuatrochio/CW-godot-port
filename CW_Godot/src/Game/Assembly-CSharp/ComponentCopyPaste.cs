using System;
using System.Collections.Generic;
using System.Reflection;
using CW.Port;
using CW.UI;

public static class ComponentCopyPaste
{
	private static HashSet<string> deniedPropertys;

	public static void CopyTo(GameObject obj, Component component)
	{
		if (!(component == null))
		{
			Copy(component, obj.AddComponent(component.GetType()));
			CW.Port.Object.Destroy(component);
		}
	}

	public static void CopyFromTo(GameObject from, GameObject to, Type[] types)
	{
		HashSet<Type> hashSet = new HashSet<Type>(types);
		Component[] components = from.GetComponents<Component>();
		Component[] array = components;
		foreach (Component component in array)
		{
			if (!(component == null) && hashSet.Contains(component.GetType()))
			{
				CopyTo(to, component);
			}
		}
	}

	public static void Copy(Component fromComponent, Component toComponent)
	{
		if (fromComponent.GetType() != toComponent.GetType())
		{
			return;
		}
		LinkedList<PropertyInfo> properties = GetProperties(fromComponent);
		LinkedList<FieldInfo> fields = GetFields(fromComponent);
		Dictionary<PropertyInfo, object> dictionary = new Dictionary<PropertyInfo, object>();
		Dictionary<FieldInfo, object> dictionary2 = new Dictionary<FieldInfo, object>();
		foreach (PropertyInfo item in properties)
		{
			dictionary[item] = item.GetValue(fromComponent, null);
		}
		foreach (FieldInfo item2 in fields)
		{
			dictionary2[item2] = item2.GetValue(fromComponent);
		}
		properties = GetProperties(toComponent);
		fields = GetFields(toComponent);
		foreach (PropertyInfo item3 in properties)
		{
			item3.SetValue(toComponent, dictionary[item3], null);
		}
		foreach (FieldInfo item4 in fields)
		{
			item4.SetValue(toComponent, dictionary2[item4]);
		}
	}

	private static LinkedList<PropertyInfo> GetProperties(Component component)
	{
		if (deniedPropertys == null)
		{
			deniedPropertys = new HashSet<string>();
			PropertyInfo[] properties = typeof(Component).GetProperties();
			foreach (PropertyInfo propertyInfo in properties)
			{
				deniedPropertys.Add(propertyInfo.Name);
			}
		}
		LinkedList<PropertyInfo> linkedList = new LinkedList<PropertyInfo>();
		PropertyInfo[] properties2 = component.GetType().GetProperties();
		PropertyInfo[] array = properties2;
		foreach (PropertyInfo propertyInfo2 in array)
		{
			if (propertyInfo2.CanWrite && propertyInfo2.CanRead && !propertyInfo2.GetGetMethod().IsStatic && !deniedPropertys.Contains(propertyInfo2.Name))
			{
				linkedList.AddLast(propertyInfo2);
			}
		}
		return linkedList;
	}

	private static LinkedList<FieldInfo> GetFields(Component component)
	{
		LinkedList<FieldInfo> linkedList = new LinkedList<FieldInfo>();
		FieldInfo[] fields = component.GetType().GetFields();
		FieldInfo[] array = fields;
		foreach (FieldInfo fieldInfo in array)
		{
			if (fieldInfo.IsPublic && !fieldInfo.IsStatic)
			{
				linkedList.AddLast(fieldInfo);
			}
		}
		return linkedList;
	}
}
