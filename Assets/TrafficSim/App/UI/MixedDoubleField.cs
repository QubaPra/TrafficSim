using System;
using UnityEngine.UIElements;

namespace TrafficSim.App
{
    /// <summary>An indeterminate number is displayed as a dash and never parsed as an accidental zero.</summary>
    public sealed class MixedDoubleField : DoubleField
    {
        public MixedDoubleField(string label=null):base(label){}
        protected override string ValueToString(double value)=>double.IsNaN(value)?"—":base.ValueToString(value);
        protected override double StringToValue(string text)=>string.IsNullOrWhiteSpace(text)||text.Trim()=="—"?double.NaN:base.StringToValue(text);
        internal static MixedDoubleField Replace(DoubleField old)
        {
            var field=new MixedDoubleField(old.label){name=old.name,tooltip=old.tooltip,isDelayed=old.isDelayed};
            field.SetValueWithoutNotify(old.value);foreach(var c in old.GetClasses())field.AddToClassList(c);
            var parent=old.parent;int index=parent.IndexOf(old);old.RemoveFromHierarchy();parent.Insert(index,field);return field;
        }
    }
}
