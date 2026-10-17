using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;

namespace LumeDrive
{
    public sealed class LocalizedUI
    {
        private readonly Window window;
        private readonly List<Action> bindings=new List<Action>();
        public LocalizedUI(Window value){window=value;Capture(value);Apply();}
        private void Add(DependencyObject obj,DependencyProperty property)
        {
            var source=obj.GetValue(property) as string;if(source==null)return;
            string prefix="",key=source;foreach(var candidate in new[]{"▦    ","◷    ","☆    ","▤    ","♲    ","↗    ","▧   ","▨   ","▷   ","+  ","↑  ","●  ","☆  "})if(key.StartsWith(candidate,StringComparison.Ordinal)){prefix=candidate;key=key.Substring(candidate.Length);break;}
            if(L.Contains(key)){string capturedKey=key,capturedPrefix=prefix;bindings.Add(()=>obj.SetValue(property,capturedPrefix+L.T(capturedKey)));}
        }
        private void Capture(DependencyObject node)
        {
            if(node is Window)Add(node,Window.TitleProperty);
            if(node is TextBlock)Add(node,TextBlock.TextProperty);
            if(node is ContentControl)Add(node,ContentControl.ContentProperty);
            if(node is FrameworkElement){Add(node,FrameworkElement.ToolTipProperty);Add(node,System.Windows.Automation.AutomationProperties.NameProperty);}
            foreach(var child in LogicalTreeHelper.GetChildren(node))if(child is DependencyObject)Capture((DependencyObject)child);
        }
        public static void Direction(Window window){window.FlowDirection=L.Code=="ar"?FlowDirection.RightToLeft:FlowDirection.LeftToRight;window.Language=XmlLanguage.GetLanguage(System.Globalization.CultureInfo.CurrentCulture.Name);}
        public void Apply(){Direction(window);foreach(var apply in bindings)apply();}
    }
}
