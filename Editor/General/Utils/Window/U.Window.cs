/*|✩ - - - - - |||
|||✩ Author:   ||| -> xi nan
|||✩ Date:     ||| -> 2023-06-26

|||✩ - - - - - |*/

#region

using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using UnityEditor;
using UnityEngine;

#endregion

namespace AIO.UEditor
{
    public partial class EHelper
    {
        #region Nested type: Window

        /// <summary>
        /// Window Util
        /// </summary>
        public static class Window
        {
            internal static readonly Dictionary<string, EditorWindow> WindowList =
                new Dictionary<string, EditorWindow>(64);

            private static string GetWindowKey(Type type, string title)
            {
                if (!type.IsSubclassOf(typeof(EditorWindow)))
                {
                    Debug.LogError("Type is not EditorWindow");
                    return string.Empty;
                }

                var bytes = Encoding.UTF8.GetBytes(string.Concat(type.FullName, '|', title));
                var key = string.Join("",
                                      new MD5CryptoServiceProvider().ComputeHash(bytes).Select(b => b.ToString("x2")).ToArray());
                return key;
            }

            internal static string GetWindowKey<T>(string title)
            where T : EditorWindow
            {
                return GetWindowKey(typeof(T), title);
            }

            private static EditorWindow Command<T>(T window)
            where T : EditorWindow
            {
                window.Show();
#if UNITY_2020_1_OR_NEWER
                window.SaveChanges();
#endif
                window.Repaint();
                return window;
            }

            private static EditorWindow Command(string key) { return Command(WindowList[key]); }

            /// <summary>
            /// 打开窗口
            /// </summary>
            /// <param name="focus">聚焦</param>
            /// <param name="utility">边框</param>
            /// <typeparam name="T"><see cref="EditorWindow"/></typeparam>
            /// <returns><see cref="EditorWindow"/></returns>
            public static T Open<T>(bool utility, bool focus)
            where T : EditorWindow
            {
                return (T)Open(typeof(T), GTContent.Empty, utility, focus);
            }

            /// <summary>
            /// 打开窗口
            /// </summary>
            /// <param name="utility">边框</param>
            /// <typeparam name="T"><see cref="EditorWindow"/></typeparam>
            /// <returns><see cref="EditorWindow"/></returns>
            public static T Open<T>(bool utility)
            where T : EditorWindow
            {
                return (T)Open(typeof(T), GTContent.Empty, utility, true);
            }

            /// <summary>
            /// 打开窗口
            /// </summary>
            /// <param name="title">标题</param>
            /// <param name="focus">聚焦</param>
            /// <param name="utility">边框</param>
            /// <typeparam name="T"><see cref="EditorWindow"/></typeparam>
            /// <returns><see cref="EditorWindow"/></returns>
            public static T Open<T>(GTContent title, bool utility, bool focus)
            where T : EditorWindow
            {
                return (T)Open(typeof(T), title, utility, focus);
            }

            /// <summary>
            /// 打开窗口
            /// </summary>
            /// <param name="title">标题</param>
            /// <param name="utility">边框</param>
            /// <typeparam name="T"><see cref="EditorWindow"/></typeparam>
            /// <returns><see cref="EditorWindow"/></returns>
            public static T Open<T>(GTContent title, bool utility)
            where T : EditorWindow
            {
                return (T)Open(typeof(T), title, utility, true);
            }

            /// <summary>
            /// 打开窗口
            /// </summary>
            /// <param name="title">标题</param>
            /// <param name="focus">聚焦</param>
            /// <param name="utility">边框</param>
            /// <typeparam name="T"><see cref="EditorWindow"/></typeparam>
            /// <returns><see cref="EditorWindow"/></returns>
            public static T Open<T>(string title, bool utility, bool focus)
            where T : EditorWindow
            {
                return (T)Open(typeof(T), GTContent.Temp(title), utility, focus);
            }

            /// <summary>
            /// 打开窗口
            /// </summary>
            /// <param name="title">标题</param>
            /// <param name="utility">边框</param>
            /// <typeparam name="T"><see cref="EditorWindow"/></typeparam>
            /// <returns><see cref="EditorWindow"/></returns>
            public static T Open<T>(string title, bool utility)
            where T : EditorWindow
            {
                return (T)Open(typeof(T), GTContent.Temp(title), utility, true);
            }

            /// <summary>
            /// 打开窗口
            /// </summary>
            /// <param name="title">标题</param>
            /// <typeparam name="T"><see cref="EditorWindow"/></typeparam>
            /// <returns><see cref="EditorWindow"/></returns>
            public static T Open<T>(string title)
            where T : EditorWindow
            {
                return (T)Open(typeof(T), GTContent.Temp(title), false, true);
            }

            /// <summary>
            /// 打开窗口
            /// </summary>
            /// <param name="types">类型数组</param>
            /// <param name="focus">聚焦</param>
            /// <typeparam name="T"><see cref="EditorWindow"/></typeparam>
            /// <returns><see cref="EditorWindow"/></returns>
            public static T Open<T>(bool focus, params Type[] types)
            where T : EditorWindow
            {
                return (T)Open(typeof(T), GTContent.Empty, focus, types);
            }

            /// <summary>
            /// 打开窗口
            /// </summary>
            /// <param name="types">类型数组</param>
            /// <typeparam name="T"><see cref="EditorWindow"/></typeparam>
            /// <returns><see cref="EditorWindow"/></returns>
            public static T Open<T>(params Type[] types)
            where T : EditorWindow
            {
                return (T)Open(typeof(T), GTContent.Empty, true, types);
            }

            /// <summary>
            /// 打开窗口
            /// </summary>
            /// <param name="title">标题</param>
            /// <param name="types">类型数组</param>
            /// <typeparam name="T"><see cref="EditorWindow"/></typeparam>
            /// <returns><see cref="EditorWindow"/></returns>
            public static T Open<T>(GTContent title, params Type[] types)
            where T : EditorWindow
            {
                return (T)Open(typeof(T), title, true, types);
            }

            /// <summary>
            /// 打开窗口
            /// </summary>
            /// <param name="title">标题</param>
            /// <param name="types">类型数组</param>
            /// <param name="focus">聚焦</param>
            /// <typeparam name="T"><see cref="EditorWindow"/></typeparam>
            /// <returns><see cref="EditorWindow"/></returns>
            public static T Open<T>(GTContent title, bool focus, params Type[] types)
            where T : EditorWindow
            {
                return (T)Open(typeof(T), title, focus, types);
            }

            /// <summary>
            /// 打开窗口
            /// </summary>
            /// <param name="types">类型数组</param>
            /// <param name="focus">聚焦</param>
            /// <typeparam name="T"><see cref="EditorWindow"/></typeparam>
            /// <returns><see cref="EditorWindow"/></returns>
            public static T Open<T>(bool focus, ICollection<Type> types)
            where T : EditorWindow
            {
                return (T)Open(typeof(T), GTContent.Empty, focus, types);
            }

            /// <summary>
            /// 打开窗口
            /// </summary>
            /// <param name="types">类型数组</param>
            /// <typeparam name="T"><see cref="EditorWindow"/></typeparam>
            /// <returns><see cref="EditorWindow"/></returns>
            public static T Open<T>(ICollection<Type> types)
            where T : EditorWindow
            {
                return (T)Open(typeof(T), GTContent.Empty, true, types);
            }

            /// <summary>
            /// 打开窗口
            /// </summary>
            /// <param name="title">标题</param>
            /// <param name="types">类型数组</param>
            /// <typeparam name="T"><see cref="EditorWindow"/></typeparam>
            /// <returns><see cref="EditorWindow"/></returns>
            public static T Open<T>(GTContent title, ICollection<Type> types)
            where T : EditorWindow
            {
                return (T)Open(typeof(T), title, true, types);
            }

            /// <summary>
            /// 打开窗口
            /// </summary>
            /// <param name="title">标题</param>
            /// <param name="types">类型数组</param>
            /// <param name="focus">聚焦</param>
            /// <typeparam name="T"><see cref="EditorWindow"/></typeparam>
            /// <returns><see cref="EditorWindow"/></returns>
            public static T Open<T>(GTContent title, bool focus, ICollection<Type> types)
            where T : EditorWindow
            {
                return (T)Open(typeof(T), title, focus, types);
            }

            /// <summary>
            /// 打开窗口
            /// </summary>
            /// <param name="rect">矩形信息</param>
            /// <param name="title">标题</param>
            /// <param name="utility">边框</param>
            /// <param name="focus">聚焦</param>
            /// <typeparam name="T"><see cref="EditorWindow"/></typeparam>
            /// <returns><see cref="EditorWindow"/></returns>
            public static T Open<T>(Rect rect, string title, bool utility = true, bool focus = true)
            where T : EditorWindow
            {
                if (string.IsNullOrEmpty(title)) title = typeof(T).Name;
                var key                                = GetWindowKey<T>(title);
                if (WindowList.TryGetValue(key, out var value)) return (T)Command(value);
                WindowList[key] = EditorWindow.GetWindowWithRect<T>(rect, utility, title, focus);
                WindowList[key].Show(true);
                return (T)Command(key);
            }

            /// <summary>
            /// 打开窗口
            /// </summary>
            /// <param name="type"><see cref="EditorWindow"/></param>
            /// <param name="rect">矩形信息</param>
            /// <param name="title">标题</param>
            /// <param name="utility">边框</param>
            /// <returns><see cref="EditorWindow"/></returns>
            public static EditorWindow Open(Type type, Rect rect, string title, bool utility = true)
            {
                if (string.IsNullOrEmpty(title)) title = type.Name;
                var key                                = GetWindowKey(type, title);
                if (WindowList.TryGetValue(key, out var value)) return Command(value);
                WindowList[key] = EditorWindow.GetWindowWithRect(type, rect, utility, title);
                WindowList[key].Show(true);
                return Command(key);
            }

            /// <summary>
            /// 释放窗口
            /// </summary>
            /// <typeparam name="T"><see cref="EditorWindow"/></typeparam>
            /// <returns><see cref="EditorWindow"/></returns>
            public static void Free<T>(T window)
            where T : EditorWindow
            {
                string title = window ? window.titleContent.text : typeof(T).Name;
                var key = GetWindowKey(typeof(T), title);
                if (!WindowList.ContainsKey(key)) return;
                WindowList.Remove(key);
            }

            #region Open Type

            /// <summary>
            /// 打开窗口
            /// </summary>
            /// <param name="type"><see cref="EditorWindow"/></param>
            public static EditorWindow Open(Type type) { return Open(type, string.Empty, false, true); }

            /// <summary>
            /// 打开窗口
            /// </summary>
            /// <param name="type"><see cref="EditorWindow"/></param>
            /// <param name="title">标题</param>
            public static EditorWindow Open(Type type, string title) { return Open(type, title, false, true); }

            /// <summary>
            /// 打开窗口
            /// </summary>
            /// <param name="type"><see cref="EditorWindow"/></param>
            /// <param name="title">标题</param>
            public static EditorWindow Open(Type type, GTContent title) { return Open(type, title, false, true); }

            /// <summary>
            /// 打开窗口
            /// </summary>
            /// <param name="type"><see cref="EditorWindow"/></param>
            /// <param name="title">标题</param>
            public static EditorWindow Open(Type type, GUIContent title) { return Open(type, title, false, true); }

            /// <summary>
            /// 打开窗口
            /// </summary>
            /// <param name="type"><see cref="EditorWindow"/></param>
            /// <param name="utility">边框</param>
            public static EditorWindow Open(Type type, bool utility) { return Open(type, GTContent.Empty, utility, true); }

            /// <summary>
            /// 打开窗口
            /// </summary>
            /// <param name="type"><see cref="EditorWindow"/></param>
            /// <param name="utility">边框</param>
            /// <param name="focus">聚焦</param>
            public static EditorWindow Open(Type type, bool utility, bool focus) { return Open(type, GTContent.Empty, utility, focus); }

            /// <summary>
            /// 打开窗口
            /// </summary>
            /// <param name="type"><see cref="EditorWindow"/></param>
            /// <param name="utility">边框</param>
            /// <param name="title">标题</param>
            /// <param name="focus">聚焦</param>
            public static EditorWindow Open(Type type, GTContent title, bool utility, bool focus) { return Open(type, title.Content, utility, focus); }

            /// <summary>
            /// 打开窗口
            /// </summary>
            /// <param name="type"><see cref="EditorWindow"/></param>
            /// <param name="utility">边框</param>
            /// <param name="title">标题</param>
            /// <param name="focus">聚焦</param>
            public static EditorWindow Open(Type type, GUIContent title, bool utility, bool focus)
            {
                if (!type.IsSubclassOf(typeof(EditorWindow)))
                {
                    Debug.LogError("Type is not EditorWindow");
                    return null;
                }

                title = ResolveTitle(type, title, false);

                var key = GetWindowKey(type, title.text);
                if (!WindowList.ContainsKey(key) || !WindowList[key])
                {
                    WindowList[key]              = ScriptableObject.CreateInstance(type) as EditorWindow;
                    WindowList[key].titleContent = title;
                    if (utility) WindowList[key].ShowUtility();
                    else WindowList[key].Show();
                }
                else if (focus)
                {
                    WindowList[key].Show();
                    WindowList[key].Focus();
                }
                else
                {
                    WindowList[key].Show();
                }
#if UNITY_2020_1_OR_NEWER
                WindowList[key].SaveChanges();
#endif
                WindowList[key].Repaint();
                return WindowList[key];
            }

            /// <summary>
            /// 打开窗口
            /// </summary>
            /// <param name="type"><see cref="EditorWindow"/></param>
            /// <param name="desiredDockNextTo">组</param>
            public static EditorWindow Open(Type type, ICollection<Type> desiredDockNextTo) { return Open(type, GTContent.Empty, true, desiredDockNextTo); }

            /// <summary>
            /// 打开窗口
            /// </summary>
            /// <param name="type"><see cref="EditorWindow"/></param>
            /// <param name="desiredDockNextTo">组</param>
            public static EditorWindow Open(Type type, params Type[] desiredDockNextTo) { return Open(type, GTContent.Empty, true, desiredDockNextTo); }

            /// <summary>
            /// 打开窗口
            /// </summary>
            /// <param name="title">标题</param>
            /// <param name="type"><see cref="EditorWindow"/></param>
            /// <param name="desiredDockNextTo">组</param>
            public static EditorWindow Open(Type type, GTContent title, ICollection<Type> desiredDockNextTo) { return Open(type, title, true, desiredDockNextTo); }

            /// <summary>
            /// 打开窗口
            /// </summary>
            /// <param name="title">标题</param>
            /// <param name="type"><see cref="EditorWindow"/></param>
            /// <param name="desiredDockNextTo">组</param>
            public static EditorWindow Open(Type type, GUIContent title, ICollection<Type> desiredDockNextTo) { return Open(type, title, true, desiredDockNextTo); }

            /// <summary>
            /// 打开窗口
            /// </summary>
            /// <param name="title">标题</param>
            /// <param name="type"><see cref="EditorWindow"/></param>
            /// <param name="desiredDockNextTo">组</param>
            public static EditorWindow Open(Type type, GTContent title, params Type[] desiredDockNextTo) { return Open(type, title, true, desiredDockNextTo); }

            /// <summary>
            /// 打开窗口
            /// </summary>
            /// <param name="title">标题</param>
            /// <param name="type"><see cref="EditorWindow"/></param>
            /// <param name="desiredDockNextTo">组</param>
            public static EditorWindow Open(Type type, GUIContent title, params Type[] desiredDockNextTo) { return Open(type, title, true, desiredDockNextTo); }

            /// <summary>
            /// 打开窗口
            /// </summary>
            /// <param name="title">标题</param>
            /// <param name="type"><see cref="EditorWindow"/></param>
            /// <param name="desiredDockNextTo">组</param>
            public static EditorWindow Open(Type type, string title, params Type[] desiredDockNextTo) { return Open(type, GTContent.Temp(title), true, desiredDockNextTo); }

            /// <summary>
            /// 打开窗口
            /// </summary>
            /// <param name="title">标题</param>
            /// <param name="type"><see cref="EditorWindow"/></param>
            /// <param name="desiredDockNextTo">组</param>
            public static EditorWindow Open(Type type, string title, ICollection<Type> desiredDockNextTo) { return Open(type, GTContent.Temp(title), true, desiredDockNextTo); }

            /// <summary>
            /// 打开窗口
            /// </summary>
            /// <param name="title">标题</param>
            /// <param name="focus">聚焦</param>
            /// <param name="type"><see cref="EditorWindow"/></param>
            /// <param name="desiredDockNextTo">组</param>
            public static EditorWindow Open(Type type, GTContent title, bool focus, ICollection<Type> desiredDockNextTo) { return Open(type, title.Content, focus, desiredDockNextTo); }

            /// <summary>
            /// 打开窗口
            /// </summary>
            /// <param name="title">标题</param>
            /// <param name="focus">聚焦</param>
            /// <param name="type"><see cref="EditorWindow"/></param>
            /// <param name="desiredDockNextTo">组</param>
            public static EditorWindow Open(Type type, GUIContent title, bool focus, ICollection<Type> desiredDockNextTo)
            {
                if (!type.IsSubclassOf(typeof(EditorWindow)))
                {
                    Debug.LogError("Type is not EditorWindow");
                    return null;
                }

                title = ResolveTitle(type, title, true);

                var key = GetWindowKey(type, title.text);
                if (!WindowList.ContainsKey(key) || WindowList[key] == null)
                {
                    WindowList[key]              = ScriptableObject.CreateInstance(type) as EditorWindow;
                    WindowList[key].titleContent = title;
                    if (AddDock(WindowList[key], desiredDockNextTo)) return WindowList[key];
                }

                if (focus)
                {
                    WindowList[key].Show(true);
                    WindowList[key].Focus();
                }
                else
                {
                    WindowList[key].Show(true);
                }
#if UNITY_2020_1_OR_NEWER
                WindowList[key].SaveChanges();
#endif
                WindowList[key].Repaint();
                return WindowList[key];
            }

            // The graph extension owns this attribute. Its older version exposes Title;
            // newer versions also supply GetTitle() and DockType.
            private const string GraphWindowAttributeName = "AIO.UEditor.GWindowAttribute";

            private static Type GraphAttributeType(Type type)
            {
                while (type != null && type.FullName != GraphWindowAttributeName) type = type.BaseType;
                return type;
            }

            private static GUIContent GraphTitle(Attribute attribute, bool loadIcon)
            {
                var type = attribute.GetType();
                if (loadIcon && type.GetMethod("GetTitle", Type.EmptyTypes) is MethodInfo getTitle)
                    return (GUIContent)getTitle.Invoke(attribute, null);
                return (GUIContent)type.GetProperty("Title")?.GetValue(attribute);
            }

            private static GUIContent ResolveTitle(Type windowType, GUIContent title, bool loadIcon)
            {
                if (!string.IsNullOrEmpty(title?.text)) return title;
                foreach (var metadata in windowType.GetCustomAttributesData())
                {
                    if (GraphAttributeType(metadata.AttributeType) == null) continue;
                    var attribute = windowType.GetCustomAttribute(metadata.AttributeType, false);
                    title = GraphTitle(attribute, loadIcon) ?? title;
                    break;
                }
                if (!string.IsNullOrEmpty(title?.text)) return title;
                return new GUIContent(title ?? GUIContent.none) { text = windowType.Name };
            }

            /// <summary>Opens the window described by the optional graph extension.</summary>
            public static EditorWindow Open(Attribute attribute)
            {
                if (attribute == null) throw new ArgumentNullException(nameof(attribute));
                var type = attribute.GetType();
                if (GraphAttributeType(type) == null || !(type.GetField("RuntimeType")?.GetValue(attribute) is Type windowType))
                    throw new ArgumentException("Expected a graph window attribute with a RuntimeType.", nameof(attribute));

                var dock = type.GetProperty("DockType")?.GetValue(attribute) as ICollection<Type>;
                return Open(windowType, GraphTitle(attribute, true), true, dock);
            }

            private static bool AddDock(EditorWindow window, ICollection<Type> desiredDockNextTo)
            {
                if (desiredDockNextTo == null || desiredDockNextTo.Count == 0) return false;
                var dockArea = typeof(EditorWindow).Assembly.GetType("UnityEditor.DockArea");
                var parent = typeof(EditorWindow).GetField("m_Parent", BindingFlags.Instance | BindingFlags.NonPublic);
                var addTab = dockArea?.GetMethod("AddTab", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic,
                                                 null, new[] { typeof(EditorWindow), typeof(bool) }, null);
                if (parent == null || addTab == null) return false;

                foreach (var desired in desiredDockNextTo)
                {
                    if (desired == null || !typeof(EditorWindow).IsAssignableFrom(desired)) continue;
                    foreach (EditorWindow peer in Resources.FindObjectsOfTypeAll(desired))
                    {
                        if (peer == window || peer.GetType() != desired) continue;
                        var host = parent.GetValue(peer);
                        if (!dockArea.IsInstanceOfType(host)) continue;
                        addTab.Invoke(host, new object[] { window, true });
                        return true;
                    }
                }
                return false;
            }

            #endregion
        }

        #endregion
    }
}