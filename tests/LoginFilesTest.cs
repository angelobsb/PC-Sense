using System;
using System.IO;
using System.Reflection;
using NitroControleLite;

class LoginFilesTest {
    static readonly MethodInfo Copy=typeof(LoginTask).GetMethod("CopyVerified",BindingFlags.Static|BindingFlags.NonPublic);
    static readonly MethodInfo Hash=typeof(LoginTask).GetMethod("FileHash",BindingFlags.Static|BindingFlags.NonPublic);
    static readonly MethodInfo PackageHash=typeof(LoginTask).GetMethod("PackageHash",BindingFlags.Static|BindingFlags.NonPublic);
    static void Require(bool value,string message) { if(!value)throw new Exception(message); }
    static bool CopyFails(string source,string target) {
        try { Copy.Invoke(null,new object[]{source,target}); return false; }
        catch(TargetInvocationException ex) { if(ex.InnerException is IOException)return true; throw; }
    }
    static void Main() {
        string dir=Path.Combine(Path.GetTempPath(),"pcsense-login-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try {
            string source=Path.Combine(dir,"source.dll"),target=Path.Combine(dir,"target.dll");
            File.WriteAllText(source,"primeira versao");
            string before=(string)Hash.Invoke(null,new object[]{source});
            string packageBefore=(string)PackageHash.Invoke(null,new object[]{new[]{source,source}});
            Copy.Invoke(null,new object[]{source,target});
            Require(File.ReadAllText(target)=="primeira versao","copia");
            Copy.Invoke(null,new object[]{source,target});
            File.WriteAllText(source,"outra versao");
            Require((string)Hash.Invoke(null,new object[]{source})!=before,"hash diferencia versoes");
            Require((string)PackageHash.Invoke(null,new object[]{new[]{target,source}})!=packageBefore,"biblioteca altera identidade do pacote");
            Require(CopyFails(source,target),"copia diferente preservada");
            Require(File.ReadAllText(target)=="primeira versao","destino preservado");
            Require(CopyFails(Path.Combine(dir,"ausente.dll"),target),"fonte ausente");
            Console.WriteLine("OK: copia de dependencias e protecao de versoes");
        } finally { Directory.Delete(dir,true); }
    }
}
