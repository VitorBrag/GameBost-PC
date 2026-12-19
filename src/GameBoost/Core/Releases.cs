using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Runtime.Serialization.Json;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace GameBoost
{
    public sealed class ReleaseAsset
    {
        public string name {get;set;}
        public string browser_download_url {get;set;}
        public string digest {get;set;}
        public long size {get;set;}
        public override string ToString(){return name;}
    }
    public sealed class GameBoostRelease
    {
        public string tag_name {get;set;}
        public bool draft {get;set;}
        public bool prerelease {get;set;}
        public string body {get;set;}
        public List<ReleaseAsset> assets {get;set;}
    }
    public static class ReleaseVersions
    {
        public const string Current="3.0.0-beta.7";
        static readonly Regex pattern=new Regex(@"^[vV]?(\d+)\.(\d+)(?:\.(\d+))?(?:-([0-9A-Za-z.-]+))?(?:\+[0-9A-Za-z.-]+)?$",
            RegexOptions.CultureInvariant);
        static Tuple<Version,string> Parse(string tag)
        {
            var m=pattern.Match(tag??"");
            if(!m.Success)return null;
            Version version;
            if(!Version.TryParse(m.Groups[1].Value+"."+m.Groups[2].Value+"."+(m.Groups[3].Success?m.Groups[3].Value:"0"),out version))return null;
            return Tuple.Create(version,m.Groups[4].Value);
        }
        public static int Compare(string left,string right)
        {
            var a=Parse(left);var b=Parse(right);
            if(a==null||b==null)return a==null?(b==null?0:-1):1;
            int compare=a.Item1.CompareTo(b.Item1);
            if(compare!=0)return compare;
            var x=a.Item2;var y=b.Item2;
            if(x==y)return 0;
            if(x.Length==0||y.Length==0)return x.Length==0?1:-1;
            var xs=x.Split('.');var ys=y.Split('.');
            for(int i=0;i<Math.Min(xs.Length,ys.Length);i++)
            {
                int xn,yn;
                bool na=int.TryParse(xs[i],NumberStyles.None,CultureInfo.InvariantCulture,out xn);
                bool nb=int.TryParse(ys[i],NumberStyles.None,CultureInfo.InvariantCulture,out yn);
                compare=na&&nb?xn.CompareTo(yn):na!=nb?(na?-1:1):string.CompareOrdinal(xs[i],ys[i]);
                if(compare!=0)return compare;
            }
            return xs.Length.CompareTo(ys.Length);
        }
        public static GameBoostRelease Latest(IEnumerable<GameBoostRelease> entries,bool beta)
        {
            return entries.Where(r=>r!=null&&!r.draft&&Parse(r.tag_name)!=null&&(beta||(!r.prerelease&&!Parse(r.tag_name).Item2.Any())))
                .OrderByDescending(r=>r.tag_name,Comparer<string>.Create(Compare)).FirstOrDefault();
        }
    }
    public static class Releases
    {
        const string Repository="/VitorBrag/GameBost-PC";
        public const string Page="https://github.com/VitorBrag/GameBost-PC/releases";
        const long FileLimit=512L*1024*1024;
        static readonly HttpClient client=Build();
        static HttpClient Build()
        {
            var result=new HttpClient(new HttpClientHandler{AllowAutoRedirect=false},true){Timeout=TimeSpan.FromSeconds(25)};
            result.DefaultRequestHeaders.UserAgent.ParseAdd("GameBoost-PC/"+ReleaseVersions.Current);
            return result;
        }

        public static bool CanDownload(ReleaseAsset asset)
        {
            Uri address;
            return asset!=null && asset.size>0&&asset.size<=FileLimit&&
                Regex.IsMatch(asset.digest??"",@"^sha256:[a-fA-F0-9]{64}$")&&
                Regex.IsMatch(asset.name??"", @"^[a-zA-Z0-9][a-zA-Z0-9._ -]{1,120}\.(exe|zip)$",RegexOptions.IgnoreCase)&&
                Uri.TryCreate(asset.browser_download_url,UriKind.Absolute,out address)&&
                address.Scheme=="https"&&address.IsDefaultPort&&address.UserInfo.Length==0&&address.Host=="github.com"&&
                address.AbsolutePath.StartsWith(Repository+"/releases/download/",StringComparison.OrdinalIgnoreCase);
        }

        public static async Task<GameBoostRelease> CheckAsync(bool beta,CancellationToken cancellation)
        {
            var url="https://api.github.com/repos"+Repository+"/releases?per_page=30";
            using(var request=new HttpRequestMessage(HttpMethod.Get,url))
            {
                request.Headers.Accept.ParseAdd("application/vnd.github+json");
                using(var response=await client.SendAsync(request,HttpCompletionOption.ResponseHeadersRead,cancellation).ConfigureAwait(false))
                {
                    response.EnsureSuccessStatusCode();
                    using(var source=await response.Content.ReadAsStreamAsync(cancellation).ConfigureAwait(false))
                    using(var data=new MemoryStream())
                    {
                        var buffer=new byte[16384];
                        while(true)
                        {
                            int count=await source.ReadAsync(buffer,0,buffer.Length,cancellation).ConfigureAwait(false);
                            if(count==0)break;
                            if(data.Length+count>3*1024*1024)throw new IOException("A lista de versões excedeu o limite de leitura.");
                            data.Write(buffer,0,count);
                        }
                        data.Position=0;
                        var items=(List<GameBoostRelease>)new DataContractJsonSerializer(typeof(List<GameBoostRelease>)).ReadObject(data);
                        return ReleaseVersions.Latest(items??new List<GameBoostRelease>(),beta);
                    }
                }
            }
        }
        static bool AssetHost(Uri url)
        {
            return url.Scheme=="https"&&url.IsDefaultPort&&url.UserInfo.Length==0&&
                (url.Host=="release-assets.githubusercontent.com"||url.Host=="objects.githubusercontent.com"||
                 (url.Host=="github.com"&&url.AbsolutePath.StartsWith(Repository+"/releases/download/",StringComparison.OrdinalIgnoreCase)));
        }
        public static async Task<string> DownloadAsync(ReleaseAsset asset,string target,IProgress<int> progress,CancellationToken cancellation)
        {
            if(!CanDownload(asset))throw new InvalidOperationException("A versão não publica um arquivo compatível com SHA-256.");
            bool exe=asset.name.EndsWith(".exe",StringComparison.OrdinalIgnoreCase);
            if(File.Exists(target))throw new IOException("Já existe um arquivo com esse nome. Escolha outro destino.");
            if(!Path.GetExtension(target).Equals(exe?".exe":".zip",StringComparison.OrdinalIgnoreCase))
                throw new IOException("Use a extensão original do arquivo.");
            var part=Path.Combine(Path.GetDirectoryName(target),".gameboost-"+Guid.NewGuid().ToString("N")+(exe?".exe":".zip"));
            try
            {
                var address=new Uri(asset.browser_download_url);
                for(int transfer=0;transfer<4;transfer++)
                {
                    if(!AssetHost(address))throw new IOException("Redirecionamento não autorizado.");
                    using(var response=await client.GetAsync(address,HttpCompletionOption.ResponseHeadersRead,cancellation).ConfigureAwait(false))
                    {
                        int code=(int)response.StatusCode;
                        if(code>=300&&code<400&&response.Headers.Location!=null)
                        {
                            address=new Uri(address,response.Headers.Location);
                            continue;
                        }
                        response.EnsureSuccessStatusCode();
                        if(response.Content.Headers.ContentLength.HasValue&&response.Content.Headers.ContentLength!=asset.size)
                            throw new IOException("O tamanho informado pelo servidor diverge da release.");
                        using(var stream=await response.Content.ReadAsStreamAsync(cancellation).ConfigureAwait(false))
                        using(var output=new FileStream(part,FileMode.CreateNew,FileAccess.Write,FileShare.None))
                        {
                            var buffer=new byte[65536];long total=0;
                            int count;
                            while((count=await stream.ReadAsync(buffer,0,buffer.Length,cancellation).ConfigureAwait(false))>0)
                            {
                                total+=count;
                                if(total>asset.size)throw new IOException("Arquivo maior do que o tamanho publicado.");
                                await output.WriteAsync(buffer,0,count,cancellation).ConfigureAwait(false);
                                if(progress!=null)progress.Report((int)(100*total/asset.size));
                            }
                            if(total!=asset.size)throw new IOException("Download incompleto.");
                        }
                        break;
                    }
                }
                if(!File.Exists(part))throw new IOException("O download excedeu o limite de redirecionamentos.");
                using(var file=File.OpenRead(part))
                using(var sha=SHA256.Create())
                {
                    var digest="sha256:"+BitConverter.ToString(sha.ComputeHash(file)).Replace("-","");
                    if(!string.Equals(digest,asset.digest,StringComparison.OrdinalIgnoreCase))throw new IOException("SHA-256 diferente do publicado na release.");
                }
                var verification="SHA-256 conferido";
                if(exe)
                {
                    int signature=Trust.Verify(part);
                    if(signature==0)verification+=" • assinatura válida";
                    else if(signature==unchecked((int)0x800B0100))verification+=" • executável sem assinatura";
                    else throw new IOException("A assinatura Authenticode do executável não pôde ser validada.");
                }
                cancellation.ThrowIfCancellationRequested();
                File.Move(part,target);
                return verification;
            }
            finally{if(File.Exists(part))File.Delete(part);}
        }
    }
}
