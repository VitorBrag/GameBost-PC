using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;

namespace GameBoost
{
    internal sealed class AcPolicy : ISetting
    {
        readonly Guid group,setting;
        readonly string[] values;
        [DllImport("powrprof.dll")] static extern uint PowerReadACValueIndex(IntPtr root,ref Guid plan,ref Guid group,ref Guid setting,out uint value);
        [DllImport("powrprof.dll")] static extern uint PowerWriteACValueIndex(IntPtr root,ref Guid plan,ref Guid group,ref Guid setting,uint value);
        public AcPolicy(string group,string setting,params string[] values)
        {this.group=new Guid(group);this.setting=new Guid(setting);this.values=values;}
        public string Read()
        {
            var plan=new Guid(PowerPlan.Balanced);var category=group;var index=setting;uint value;
            return PowerReadACValueIndex(IntPtr.Zero,ref plan,ref category,ref index,out value)==0?value.ToString(CultureInfo.InvariantCulture):"indisponível";
        }
        public bool Accepts(string value)
        {
            uint n;
            return values.Length==0?uint.TryParse(value,NumberStyles.None,CultureInfo.InvariantCulture,out n):values.Contains(value);
        }
        public void Write(string value)
        {
            if(!Accepts(value))throw new InvalidDataException();
            var plan=new Guid(PowerPlan.Balanced);var category=group;var index=setting;
            if(PowerWriteACValueIndex(IntPtr.Zero,ref plan,ref category,ref index,uint.Parse(value,CultureInfo.InvariantCulture))!=0)
                throw new InvalidOperationException("O Windows recusou a alteração no plano Equilibrado.");
            var current=new PowerPlan();
            if(current.Read()==PowerPlan.Balanced)current.Write(PowerPlan.Balanced);
        }
    }
    internal sealed class MemoryAgent : ISetting
    {
        readonly string feature;
        public MemoryAgent(bool compression){feature=compression?"MemoryCompression":"ApplicationLaunchPrefetching";}
        public string Read(){return Commands.ReadPS("(Get-MMAgent)."+feature);}
        public bool Accepts(string value){return value=="True"||value=="False";}
        public void Write(string value)
        {
            if(!Accepts(value))throw new InvalidDataException();
            Commands.Admin((value=="True"?"Enable":"Disable")+"-MMAgent -"+feature);
        }
    }
}
