// Copy into Assets/Editor of an isolated Unity project containing Common and the
// graph extension's GWindowAttribute. Run -executeMethod WindowProbe.Run in batch mode.
// Both the Title-only provider and the provider with GetTitle/DockType are supported.
using System;
using System.Reflection;
using AIO.UEditor;
using UnityEditor;
using UnityEngine;

internal class PlainProbeWindow : EditorWindow { }
internal class AnchorProbeWindow : EditorWindow { }

[AIO.UEditor.GWindow("Window metadata", "Tooltip")]
internal class MarkedProbeWindow : EditorWindow { }

public static class WindowProbe
{
    private static void Check(bool passed, string step)
    {
        if (!passed) throw new InvalidOperationException("Window probe: " + step);
        Debug.Log("WINDOW_OK " + step);
    }

    public static void Run()
    {
        var anchor = EditorWindow.GetWindow<AnchorProbeWindow>();
        EditorWindow plain = null, marked = null, explicitTitle = null;
        try
        {
            plain = EHelper.Window.Open<PlainProbeWindow>(false);
            Check(plain.titleContent.text == "PlainProbeWindow" && string.IsNullOrEmpty(GUIContent.none.text), "fallback title");
            var type = typeof(MarkedProbeWindow);
            var attr = type.GetCustomAttribute<GWindowAttribute>(false);
            attr.RuntimeType = type;
            var dock = attr.GetType().GetField("Dock");
            if (dock != null) dock.SetValue(attr, new[] { typeof(AnchorProbeWindow).AssemblyQualifiedName });
            marked = dock != null ? EHelper.Window.Open(attr) :
                EHelper.Window.Open(type, attr.Title, new[] { typeof(AnchorProbeWindow) });
            Check(marked.titleContent.text == "Window metadata" && marked.titleContent.tooltip == "Tooltip", "metadata title");
            var parent = typeof(EditorWindow).GetField("m_Parent", BindingFlags.Instance | BindingFlags.NonPublic);
            var host = parent.GetValue(anchor);
            Debug.Log("HOST " + host?.GetType() + " TARGET " + parent.GetValue(marked)?.GetType());
            Check(host != null && host.GetType().Name == "DockArea" && object.ReferenceEquals(host, parent.GetValue(marked)), "same dock area");
            Check(EHelper.Window.Open(attr) == marked, "attribute call reuses instance");
            Check(EHelper.Window.Open(type) == marked, "type lookup uses metadata");
            explicitTitle = EHelper.Window.Open(type, new GUIContent("Explicit", "custom"), false, false);
            Check(explicitTitle != marked && explicitTitle.titleContent.text == "Explicit" && explicitTitle.titleContent.tooltip == "custom", "explicit title wins");
        }
        finally
        {
            if (plain) plain.Close();
            if (explicitTitle) explicitTitle.Close();
            if (marked) marked.Close();
            if (anchor) anchor.Close();
        }
    }
}
