using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using UnityCliBridge.Models;

namespace UnityCliBridge.Handlers
{
    /// <summary>
    /// Code injection: auto-usings, helper methods, class/method detection.
    /// </summary>
    public static partial class ScriptExecutionHandler
    {
        /// <summary>
        /// Usings auto-injected before user code. Already-present usings in user code are skipped.
        /// </summary>
        internal static readonly string[] AutoUsings = new string[]
        {
            "using System;",
            "using System.Text;",
            "using System.Collections.Generic;",
            "using System.Linq;",
            "using System.Reflection;",
            "using System.Threading.Tasks;",   // async 跨帧模式所需
            "using System.IO;",
            "using static ScriptHelper;",
            "using UnityEngine;",
            "using UnityEditor;",              // Editor 查询(AssetDatabase/Selection 等)
            "using FairyGUI;",                 // UI 查询(GRoot/GComponent 等)
            "using FairyGUI.Utils;",
            "using Cysharp.Threading.Tasks;",  // UniTask
            "using AOT;",                      // AOT 入口与工具
            "using Hotfix;",                   // 热更入口
            "using Hotfix.Framework.Core;",    // GlobalModule / ModuleManager
            "using Hotfix.Game.Config;",       // 配置表
            "using Hotfix.Game.Proto;",        // 协议消息
            "using Hotfix.Game.UI;",           // 界面
            "using UnityCliBridge.Models;",     // IScriptTask 所在命名空间
        };

        /// <summary>
        /// Helper class appended to user code. Provides Inspect/InspectType for runtime member discovery.
        /// Features: basic-type short-circuit, full generic names, ByRef/array unwrap, open generic
        /// parameter display (`T`), method generic arg suffix (`M<T>`), clean full name,
        /// static-class tag, exception type in errors, line-boundary truncation (4KB limit).
        /// </summary>
        internal static readonly string HelperCode = @"
public static class ScriptHelper
{
    public static string Inspect(object obj)
    {
        if (obj == null) return ""null"";
        var t = obj.GetType();
        if (t.IsPrimitive || t.IsEnum || obj is string || obj is decimal)
            return obj.ToString() + "" ["" + TypeName(t) + ""]"";
        var lines = new List<string>();
        lines.Add(TypeName(t) + "" ("" + FullTypeName(t) + "")"");
        lines.Add(""Properties:"");
        foreach (var p in t.GetProperties(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static))
        {
            try
            {
                object val = p.GetIndexParameters().Length > 0 ? null : p.GetValue(obj);
                lines.Add(""  "" + p.Name + "" ["" + TypeName(p.PropertyType) + ""] = "" + FmtVal(val));
            }
            catch (Exception ex) { lines.Add(""  "" + p.Name + "" ["" + TypeName(p.PropertyType) + ""] = <"" + ex.GetType().Name + "">""); }
        }
        lines.Add(""Methods:"");
        foreach (var m in t.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static))
        {
            if (m.DeclaringType == typeof(object) || m.IsSpecialName) continue;
            var parms = string.Join("", "", m.GetParameters().Select(p => TypeName(p.ParameterType)));
            var mn = m.Name;
            if (m.ContainsGenericParameters)
            {
                var tps = string.Join("", "", m.GetGenericArguments().Select(TypeName));
                mn = mn + ""<"" + tps + "">"";
            }
            lines.Add(""  "" + TypeName(m.ReturnType) + "" "" + mn + ""("" + parms + "")"");
        }
        return Truncate(string.Join(""\n"", lines));
    }
    public static string InspectType(Type type)
    {
        var lines = new List<string>();
        var tag = (type.IsAbstract && type.IsSealed) ? ""[static class]"" : ""[static members only]"";
        lines.Add(TypeName(type) + "" ("" + FullTypeName(type) + "") "" + tag);
        lines.Add(""Properties:"");
        foreach (var p in type.GetProperties(BindingFlags.Public | BindingFlags.Static))
        {
            try
            {
                var val = p.GetValue(null);
                lines.Add(""  "" + p.Name + "" ["" + TypeName(p.PropertyType) + ""] = "" + FmtVal(val));
            }
            catch (Exception ex) { lines.Add(""  "" + p.Name + "" ["" + TypeName(p.PropertyType) + ""] = <"" + ex.GetType().Name + "">""); }
        }
        lines.Add(""Methods:"");
        foreach (var m in type.GetMethods(BindingFlags.Public | BindingFlags.Static))
        {
            if (m.DeclaringType == typeof(object) || m.IsSpecialName) continue;
            var parms = string.Join("", "", m.GetParameters().Select(p => TypeName(p.ParameterType)));
            var mn = m.Name;
            if (m.ContainsGenericParameters)
            {
                var tps = string.Join("", "", m.GetGenericArguments().Select(TypeName));
                mn = mn + ""<"" + tps + "">"";
            }
            lines.Add(""  "" + TypeName(m.ReturnType) + "" "" + mn + ""("" + parms + "")"");
        }
        return Truncate(string.Join(""\n"", lines));
    }
    static string FmtVal(object v)
    {
        if (v == null) return ""null"";
        if (v is System.Collections.ICollection c) return ""["" + TypeName(v.GetType()) + "" Count="" + c.Count + ""]"";
        var vt = v.GetType();
        if (vt.IsPrimitive || vt.IsEnum || v is string || v is decimal) return v.ToString();
        return ""["" + TypeName(vt) + ""]"";
    }
    static string TypeName(Type t)
    {
        if (t.IsByRef) return TypeName(t.GetElementType());
        if (t.IsArray) return TypeName(t.GetElementType()) + ""[]"";
        if (t.IsGenericParameter) return t.Name;
        if (!t.IsGenericType) return t.Name;
        var name = t.Name;
        var idx = name.IndexOf('`');
        if (idx > 0) name = name.Substring(0, idx);
        var args = string.Join("", "", t.GetGenericArguments().Select(TypeName));
        return name + ""<"" + args + "">"";
    }
    static string FullTypeName(Type t)
    {
        if (t.IsByRef) t = t.GetElementType();
        var ns = t.Namespace;
        if (string.IsNullOrEmpty(ns)) return TypeName(t);
        return ns + ""."" + TypeName(t);
    }
    static string Truncate(string s)
    {
        if (s.Length <= 4096) return s;
        var cut = s.LastIndexOf('\n', 4096);
        if (cut < 0) cut = 4096;
        return s.Substring(0, cut) + ""\n... (truncated, "" + s.Length + "" chars total)"";
    }
}
";

        /// <summary>
        /// Prepend auto-usings that are not already present in user code.
        /// </summary>
        private static string InjectUsings(string code) => InjectUsings(code, AutoUsings);

        /// <summary>
        /// Prepend the given usings that are not already present in user code.
        /// </summary>
        internal static string InjectUsings(string code, string[] usings)
        {
            var existing = new HashSet<string>();
            foreach (var line in code.Split('\n'))
            {
                var trimmed = line.Trim();
                if (trimmed.StartsWith("using ") && trimmed.EndsWith(";"))
                    existing.Add(trimmed);
                else if (!string.IsNullOrWhiteSpace(trimmed) && !trimmed.StartsWith("//"))
                    break;
            }

            var injected = new List<string>();
            foreach (var usng in usings)
            {
                if (!existing.Contains(usng))
                    injected.Add(usng);
            }

            if (injected.Count == 0) return code;
            return string.Join("\n", injected) + "\n" + code;
        }

        /// <summary>
        /// Extract the first public class name and its first public static method name from syntax tree.
        /// </summary>
        internal static (string className, string methodName) AutoDetectClassAndMethod(SyntaxNode root)
        {
            string className = null;
            string methodName = null;

            var classDecl = root.DescendantNodes().OfType<ClassDeclarationSyntax>().FirstOrDefault();
            if (classDecl == null) return (null, null);

            className = classDecl.Identifier.Text;

            var methodDecl = classDecl.Members.OfType<MethodDeclarationSyntax>()
                .FirstOrDefault(m => m.Modifiers.Any(k => k.IsKind(SyntaxKind.PublicKeyword))
                                  && m.Modifiers.Any(k => k.IsKind(SyntaxKind.StaticKeyword)));
            if (methodDecl != null)
                methodName = methodDecl.Identifier.Text;

            return (className, methodName);
        }

        /// <summary>方法返回 Task 或 Task&lt;T&gt; 即视为 async 路径。</summary>
        internal static bool IsAsyncMethod(MethodInfo method)
        {
            return method != null && typeof(Task).IsAssignableFrom(method.ReturnType);
        }

        /// <summary>方法首个参数是否为 IScriptTask(决定是否注入上下文实例)。</summary>
        internal static bool WantsScriptTaskParam(MethodInfo method)
        {
            var ps = method?.GetParameters();
            return ps != null && ps.Length == 1 && ps[0].ParameterType == typeof(IScriptTask);
        }
    }
}
