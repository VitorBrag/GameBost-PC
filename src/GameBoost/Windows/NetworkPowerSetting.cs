using System;
using System.IO;

namespace GameBoost
{
    internal sealed class NetworkPowerSetting : ISetting
    {
        readonly string select;
        public NetworkPowerSetting(Guid adapter)
        {
            // Resolve the physical interface on every access so a renamed or reused alias cannot be targeted.
            select="$adapter=Get-NetAdapter -Physical | Where-Object { [guid]$_.InterfaceGuid -eq [guid]'"+
                adapter.ToString("D")+"' } | Select-Object -First 1; "+
                "$name=if($adapter){[System.Management.Automation.WildcardPattern]::Escape($adapter.Name)}; ";
        }
        public string Read()
        {
            return Commands.ReadPS(select+
                "if(!$adapter){'indisponível'}else{[string](Get-NetAdapterPowerManagement -Name $name).SelectiveSuspend}");
        }
        public bool Accepts(string value){return value=="Enabled"||value=="Disabled";}
        public void Write(string value)
        {
            if(!Accepts(value))throw new InvalidDataException();
            Commands.Admin(select+"if(!$adapter){throw 'Adaptador físico indisponível'}; "+
                "$state=Get-NetAdapterPowerManagement -Name $name; "+
                "if($state.SelectiveSuspend -notin @('Enabled','Disabled')){throw 'O driver não oferece o ajuste'}; "+
                "Set-NetAdapterPowerManagement -InputObject $state -SelectiveSuspend "+value+" -NoRestart -Confirm:$false");
        }
    }
}
