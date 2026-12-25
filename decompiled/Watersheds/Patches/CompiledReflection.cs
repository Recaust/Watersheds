using System;
using System.Linq.Expressions;
using System.Reflection;
using HarmonyLib;

namespace Watersheds.Patches;

internal static class CompiledReflection
{
	public static Func<TInstance, TField> InstanceFieldGetter<TInstance, TField>(string fieldName, bool nonPublic)
	{
		BindingFlags bindingAttr = (BindingFlags)(4 | (nonPublic ? 32 : 16));
		FieldInfo field = typeof(TInstance).GetField(fieldName, bindingAttr);
		ParameterExpression parameterExpression = Expression.Parameter(typeof(TInstance), "instance");
		Expression expression = Expression.Field(parameterExpression, field);
		if (field.FieldType != typeof(TField))
		{
			expression = Expression.Convert(expression, typeof(TField));
		}
		return Expression.Lambda<Func<TInstance, TField>>(expression, new ParameterExpression[1] { parameterExpression }).Compile();
	}

	public static Func<object, TField> ObjectFieldGetter<TField>(Type declaringType, string fieldName)
	{
		FieldInfo fieldInfo = ((declaringType == null) ? null : AccessTools.Field(declaringType, fieldName));
		if (fieldInfo == null)
		{
			return null;
		}
		ParameterExpression parameterExpression = Expression.Parameter(typeof(object), "instance");
		Expression expression = Expression.Field(Expression.Convert(parameterExpression, declaringType), fieldInfo);
		if (fieldInfo.FieldType != typeof(TField))
		{
			expression = Expression.Convert(expression, typeof(TField));
		}
		return Expression.Lambda<Func<object, TField>>(expression, new ParameterExpression[1] { parameterExpression }).Compile();
	}

	public static TDelegate InstanceMethodCaller<TDelegate>(Type instanceType, string methodName, Type returnType, params Type[] argTypes) where TDelegate : Delegate
	{
		if (instanceType == null)
		{
			return null;
		}
		MethodInfo methodInfo = AccessTools.Method(instanceType, methodName, argTypes) ?? AccessTools.Method(instanceType, methodName);
		if (methodInfo == null)
		{
			return null;
		}
		ParameterInfo[] parameters = methodInfo.GetParameters();
		if (parameters.Length != argTypes.Length)
		{
			return null;
		}
		try
		{
			ParameterExpression parameterExpression = Expression.Parameter(typeof(object), "instance");
			ParameterExpression[] array = new ParameterExpression[argTypes.Length];
			Expression[] array2 = new Expression[argTypes.Length];
			for (int i = 0; i < argTypes.Length; i++)
			{
				array[i] = Expression.Parameter(argTypes[i], $"arg{i}");
				array2[i] = ((parameters[i].ParameterType == argTypes[i]) ? ((Expression)array[i]) : ((Expression)Expression.Convert(array[i], parameters[i].ParameterType)));
			}
			MethodCallExpression methodCallExpression = Expression.Call(Expression.Convert(parameterExpression, instanceType), methodInfo, array2);
			Expression body = ((methodInfo.ReturnType == returnType) ? ((Expression)methodCallExpression) : ((Expression)Expression.Convert(methodCallExpression, returnType)));
			ParameterExpression[] array3 = new ParameterExpression[argTypes.Length + 1];
			array3[0] = parameterExpression;
			Array.Copy(array, 0, array3, 1, argTypes.Length);
			return Expression.Lambda<TDelegate>(body, array3).Compile();
		}
		catch (Exception)
		{
			return null;
		}
	}
}
