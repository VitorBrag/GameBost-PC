using System;
using System.Diagnostics;
using System.Globalization;
using System.Threading;

namespace GameBoost
{
    internal sealed class ServiceTrial : IDisposable
    {
        public const string Origin="Teste temporário de serviço";
        public const int Minutes=10;
        readonly Process worker;
        readonly EventWaitHandle stop;
        public bool Finished {get{return worker.HasExited;}}

        ServiceTrial(Process worker,EventWaitHandle stop){this.worker=worker;this.stop=stop;}

        public static ServiceTrial Start(string name,string before)
        {
            if(!ServiceReview.CanOffer(name,before,true,false))throw new InvalidOperationException("Serviço ou valor inicial fora do teste autorizado.");
            string prefix=@"Local\GameBoost.ServiceTrial."+Guid.NewGuid().ToString("N");
            var stop=new EventWaitHandle(false,EventResetMode.ManualReset,prefix+".restore");
            Process worker=null;
            try
            {
                using(var ready=new EventWaitHandle(false,EventResetMode.ManualReset,prefix+".ready"))
                using(var owner=Process.GetCurrentProcess())
                {
                    worker=Commands.BeginAdmin(Script(name,before,prefix,owner.Id,owner.StartTime.ToUniversalTime().Ticks));
                    var clock=Stopwatch.StartNew();
                    while(!ready.WaitOne(250))
                    {
                        if(worker.HasExited)throw new InvalidOperationException("O Windows recusou o teste do serviço ou a checagem de dependências mudou.");
                        if(clock.Elapsed.TotalSeconds>30)throw new TimeoutException("A preparação do teste foi interrompida e a reversão foi solicitada.");
                    }
                    return new ServiceTrial(worker,stop);
                }
            }
            catch
            {
                stop.Set();
                if(worker!=null){worker.WaitForExit(3500);worker.Dispose();}
                stop.Dispose();
                throw;
            }
        }

        static string Script(string name,string before,string prefix,int ownerPid,long ownerBirth)
        {
            string mode=before=="2d"?"delayed-auto":before=="2"?"auto":"demand";
            return "$name='"+name+"'; $before='"+before+"'; $mode='"+mode+"'; $token='"+prefix+"'; $pidOwner="+
                ownerPid.ToString(CultureInfo.InvariantCulture)+"; $birth=[long]"+ownerBirth.ToString(CultureInfo.InvariantCulture)+
                "; $minutes="+Minutes.ToString(CultureInfo.InvariantCulture)+";\n"+@"
$path='HKLM:\SYSTEM\CurrentControlSet\Services\'+$name
$sc=Join-Path ([Environment]::SystemDirectory) 'sc.exe'
function Read-Startup {
  $config=Get-ItemProperty -LiteralPath $path
  if ($config.Start -eq 2 -and $config.DelayedAutoStart -eq 1) { return '2d' }
  return [string]$config.Start
}
function Set-Startup([string]$value) {
  & $sc config $name 'start=' $value | Out-Null
  if ($LASTEXITCODE -ne 0) { throw 'config' }
}
$ready=[Threading.EventWaitHandle]::OpenExisting($token+'.ready')
$stop=[Threading.EventWaitHandle]::OpenExisting($token+'.restore')
$attempted=$false
$externalChange=$false
try {
  $owner=[Diagnostics.Process]::GetProcessById($pidOwner)
  if ($owner.StartTime.ToUniversalTime().Ticks -ne $birth -or $owner.HasExited) { throw 'owner' }
  if ((Read-Startup) -ne $before) { throw 'changed' }
  foreach ($dependent in (Get-Service -Name $name).DependentServices) {
    if ($dependent.Status -ne 'Stopped' -or $dependent.StartType -ne 'Disabled') { throw 'dependent' }
  }
  $group=(Get-ItemProperty -LiteralPath $path).Group
  if ($group) {
    foreach ($key in Get-ChildItem -LiteralPath 'HKLM:\SYSTEM\CurrentControlSet\Services') {
      $peer=Get-ItemProperty -LiteralPath $key.PSPath
      if ($peer.Start -ne 4 -and $peer.DependOnGroup -contains $group) { throw 'group dependent' }
    }
  }
  if ($stop.WaitOne(0) -or $owner.HasExited -or (Read-Startup) -ne $before) { throw 'cancelled' }
  $attempted=$true
  Set-Startup 'disabled'
  if ((Read-Startup) -ne '4') { throw 'unverified' }
  $null=$ready.Set()
  $timer=[Diagnostics.Stopwatch]::StartNew()
  while ($timer.Elapsed.TotalMinutes -lt $minutes -and !$owner.HasExited -and !$stop.WaitOne(1000)) {
    if ((Read-Startup) -ne '4') { $externalChange=$true; break }
  }
} finally {
  try {
    if ($attempted -and !$externalChange -and (Read-Startup) -eq '4') { Set-Startup $mode }
  } finally {
    $ready.Dispose()
    $stop.Dispose()
    if ($owner) { $owner.Dispose() }
  }
}
if ($attempted -and (Read-Startup) -ne $before) { throw 'restoration not confirmed' }";
        }

        public void RequestRestore(){stop.Set();}
        public bool WaitForRestore(int milliseconds){return worker.WaitForExit(milliseconds);}
        public void Dispose(){stop.Dispose();worker.Dispose();}
    }
}
