using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Security.Cryptography;
using System.Text.RegularExpressions;

namespace Lotus {
    internal sealed class Update {
        internal const string Repository="blackmons5/lotus-gecis";
        const long Publisher=148794073;
        const string FileName="LotusGecis.exe";
        const int Limit=16*1024*1024;
        internal static readonly Version Current=Assembly.GetExecutingAssembly().GetName().Version;
        internal readonly Version Version;
        readonly string hash;
        readonly int size;
        [DataContract] class Account {
            [DataMember] public long id { get; set; }
        }
        [DataContract] class Asset {
            [DataMember] public string name { get; set; }
            [DataMember] public string digest { get; set; }
            [DataMember] public int size { get; set; }
            [DataMember] public Account uploader { get; set; }
        }
        [DataContract] class Release {
            [DataMember] public string tag_name { get; set; }
            [DataMember] public Account author { get; set; }
            [DataMember] public bool draft { get; set; }
            [DataMember] public bool prerelease { get; set; }
            [DataMember] public Asset[] assets { get; set; }
            [DataMember] public string body { get; set; }
        }
        Update(Version v,string sha,int length) { Version=v; hash=sha; size=length; }

        static byte[] Fetch(string address,int limit) {
            var request=(HttpWebRequest)WebRequest.Create(address);
            request.UserAgent="LotusGecis/"+Current.ToString(3);
            request.Timeout=request.ReadWriteTimeout=15000;
            request.MaximumAutomaticRedirections=4;
            using (var response=(HttpWebResponse)request.GetResponse()) {
                if (response.ResponseUri.Scheme!="https" || response.ContentLength>limit)
                    throw new InvalidDataException("Geçersiz GitHub yanıtı.");
                using (var input=response.GetResponseStream())
                using (var output=new MemoryStream()) {
                    var b=new byte[32768];
                    int n;
                    while ((n=input.Read(b,0,b.Length))>0) {
                        if (output.Length+n>limit) throw new InvalidDataException("Dosya çok büyük.");
                        output.Write(b,0,n);
                    }
                    return output.ToArray();
                }
            }
        }
        internal static Update Latest() {
            ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
            return Parse(Fetch("https://api.github.com/repos/"+Repository+"/releases/latest",1024*1024));
        }
        internal static Update Parse(byte[] json) {
            Release r;
            using (var stream=new MemoryStream(json))
                r=(Release)new DataContractJsonSerializer(typeof(Release)).ReadObject(stream);
            if (r==null || r.draft || r.prerelease || r.author==null || r.author.id!=Publisher ||
                !Regex.IsMatch(r.tag_name ?? "",@"\Av\d{1,5}\.\d{1,5}\.\d{1,5}\z"))
                throw new InvalidDataException("Yayıncı veya sürüm etiketi doğrulanamadı.");
            var version=new Version(r.tag_name.Substring(1)+".0");
            var file=(r.assets ?? new Asset[0]).SingleOrDefault(a=>a.name==FileName);
            if (file==null || file.uploader==null || file.uploader.id!=Publisher || file.size<=0 || file.size>Limit)
                throw new InvalidDataException("Sürüm dosyası doğrulanamadı.");
            string digest=file.digest;
            if (String.IsNullOrEmpty(digest)) {
                Match m=Regex.Match(r.body ?? "",@"(?m)^SHA256: ([0-9a-fA-F]{64})\r?$");
                if (m.Success) digest="sha256:"+m.Groups[1].Value;
            }
            if (!Regex.IsMatch(digest ?? "",@"\Asha256:[a-fA-F0-9]{64}\z"))
                throw new InvalidDataException("Sürümün SHA-256 özeti yok.");
            return new Update(version,digest.Substring(7),file.size);
        }
        internal byte[] Download() {
            string url="https://github.com/"+Repository+"/releases/download/v"+Version.ToString(3)+"/"+FileName;
            byte[] bytes=Fetch(url,size);
            Check(bytes);
            return bytes;
        }
        internal void Check(byte[] bytes) {
            using (var sha=SHA256.Create()) {
                string actual=BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-","");
                if (bytes.Length!=size || !String.Equals(hash,actual,StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("SHA-256 doğrulaması başarısız oldu.");
            }
        }
        internal string Install(byte[] bytes,string path) {
            if (Version<=Current) throw new InvalidOperationException("Daha yeni bir sürüm bulunamadı.");
            Check(bytes);
            string id=Guid.NewGuid().ToString("N");
            string stage=path+"."+id+".tmp";
            string backup=path+"."+Current.ToString(3)+"."+id.Substring(0,8)+".bak";
            using (var stream=new FileStream(stage,FileMode.CreateNew,FileAccess.Write,FileShare.None)) {
                stream.Write(bytes,0,bytes.Length);
                stream.Flush(true);
            }
            try {
                Check(File.ReadAllBytes(stage));
                var info=AssemblyName.GetAssemblyName(stage);
                if (info.Version!=Version || info.Name!="LotusGecis")
                    throw new InvalidDataException("Dosyanın sürümü veya uygulama adı eşleşmiyor.");
                // Windows allows renaming a running image on local NTFS. Never run the download automatically.
                File.Move(path,backup);
                try { File.Move(stage,path); }
                catch { File.Move(backup,path); throw; }
                return backup;
            } finally {
                if (File.Exists(stage)) File.Delete(stage);
            }
        }
    }
}
