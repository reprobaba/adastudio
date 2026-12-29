using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;

namespace AdaStudio {
    internal sealed class Storage : IDisposable {
        [DllImport("winsqlite3",CharSet=CharSet.Unicode,CallingConvention=CallingConvention.Cdecl)] static extern int sqlite3_open16(string filename,out IntPtr db);
        [DllImport("winsqlite3",CharSet=CharSet.Unicode,CallingConvention=CallingConvention.Cdecl)] static extern int sqlite3_prepare16_v2(IntPtr db,string sql,int length,out IntPtr stmt,IntPtr tail);
        [DllImport("winsqlite3",CharSet=CharSet.Unicode,CallingConvention=CallingConvention.Cdecl)] static extern int sqlite3_bind_text16(IntPtr stmt,int index,string text,int bytes,IntPtr destructor);
        [DllImport("winsqlite3",CallingConvention=CallingConvention.Cdecl)] static extern int sqlite3_step(IntPtr stmt);
        [DllImport("winsqlite3",CallingConvention=CallingConvention.Cdecl)] static extern IntPtr sqlite3_column_text16(IntPtr stmt,int col);
        [DllImport("winsqlite3",CallingConvention=CallingConvention.Cdecl)] static extern int sqlite3_column_count(IntPtr stmt);
        [DllImport("winsqlite3",CallingConvention=CallingConvention.Cdecl)] static extern int sqlite3_finalize(IntPtr stmt);
        [DllImport("winsqlite3",CallingConvention=CallingConvention.Cdecl)] static extern int sqlite3_close(IntPtr db);
        [DllImport("winsqlite3",CallingConvention=CallingConvention.Cdecl)] static extern int sqlite3_busy_timeout(IntPtr db,int ms);
        IntPtr db;readonly object sync=new object();
        [DllImport("winsqlite3",CallingConvention=CallingConvention.Cdecl)]
        static extern int sqlite3_open_v2(byte[] path,out IntPtr handle,int flags,IntPtr vfs);
        Storage(){}
        internal int Import(string path){
            if(new FileInfo(path).Length>67108864)throw new InvalidDataException("En fazla 64 MB boyutunda bir Ada dosyası seç.");
            using var old=new Storage();
            Check(sqlite3_open_v2(System.Text.Encoding.UTF8.GetBytes(path+"\0"),out old.db,1,IntPtr.Zero));
            old.Query("PRAGMA trusted_schema=OFF");
            if(old.Query("SELECT type FROM sqlite_master WHERE name='items'").SingleOrDefault()?[0]!="table"||
               old.Query("PRAGMA quick_check(1)")[0][0]!="ok")throw new InvalidDataException("Geçersiz Ada dosyası.");
            var rows=old.Query("SELECT kind,role,body,created FROM items WHERE kind IN ('task','memory','chat','event') AND length(body)<=20000 AND length(role)<=80 AND length(created)<=60 ORDER BY id LIMIT 10001");
            if(rows.Count>10000)throw new InvalidDataException("En fazla 10.000 kayıt içe aktarılabilir.");
            lock(sync){
                Query("BEGIN IMMEDIATE");
                try{
                    var existing=new HashSet<string>(Query("SELECT kind,role,body,created FROM items").Select(x=>GeminiLive.Json(x)));
                    int count=0;
                    foreach(var r in rows){
                        if(!existing.Add(GeminiLive.Json(r)))continue;
                        Query("INSERT INTO items(kind,role,body,created) VALUES(?,?,?,?)",r);count++;
                    }
                    Query("COMMIT");return count;
                }catch{Query("ROLLBACK");throw;}
            }
        }
        public Storage(string dir){
            Directory.CreateDirectory(dir);Check(sqlite3_open16(Path.Combine(dir,"ada.sqlite"),out db));sqlite3_busy_timeout(db,3500);
            Query("CREATE TABLE IF NOT EXISTS items(id INTEGER PRIMARY KEY, kind TEXT NOT NULL, role TEXT NOT NULL, body TEXT NOT NULL, created TEXT NOT NULL)");
            Query("CREATE TABLE IF NOT EXISTS prefs(k TEXT PRIMARY KEY,v TEXT NOT NULL)");
        }
        static void Check(int code){if(code!=0)throw new InvalidOperationException("Ada veritabanına erişilemedi ("+code+").");}
        List<string[]> Query(string sql,params string[] values){
            lock(sync){IntPtr st;Check(sqlite3_prepare16_v2(db,sql,-1,out st,IntPtr.Zero));
                try{for(int i=0;i<values.Length;i++)Check(sqlite3_bind_text16(st,i+1,values[i],values[i].Length*2,new IntPtr(-1)));
                    var list=new List<string[]>();int rc;
                    while((rc=sqlite3_step(st))==100){
                        var r=new string[sqlite3_column_count(st)];for(int i=0;i<r.Length;i++)r[i]=Marshal.PtrToStringUni(sqlite3_column_text16(st,i))??"";list.Add(r);
                    }if(rc!=101)Check(rc);return list;
                }finally{sqlite3_finalize(st);}
            }
        }
        public void Pref(string key,string value){Query("INSERT OR REPLACE INTO prefs(k,v) VALUES(?,?)",key,value);}
        public void ResetMicPermissions(){Query("DELETE FROM prefs WHERE k LIKE 'micApproval:%'");}
        public string Get(string key,string fallback=""){var rows=Query("SELECT v FROM prefs WHERE k=?",key);return rows.Count==0?fallback:rows[0][0];}
        public void Add(string kind,string role,string text){if(LocalCore.SensitiveText.LooksSensitive(text))text="[Hassas içerik kaydedilmedi]";if(!String.IsNullOrWhiteSpace(text))Query("INSERT INTO items(kind,role,body,created) VALUES(?,?,?,?)",kind,role,text,DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));}
        public void Remove(string kind,string id){if(kind=="task"||kind=="memory")Query("DELETE FROM items WHERE kind=? AND id=?",kind,id);}
        public object[] Items(){return Query("SELECT id,kind,role,body,created FROM items WHERE kind IN ('task','memory') OR id IN (SELECT id FROM items WHERE kind IN ('chat','event') ORDER BY id DESC LIMIT 300) ORDER BY id DESC").Select(r=>(object)new{id=r[0],kind=r[1],role=r[2],text=r[3],time=r[4]}).ToArray();}
        internal string[] FindLocal(string kind,string words){
            string needle=LocalCore.Dialogue.Plain(words??"");
            return Query("SELECT body FROM items WHERE kind=? ORDER BY id DESC",kind)
                .Select(r=>r[0]).Where(line=>needle==""||LocalCore.Dialogue.Plain(line).Contains(needle)).Take(20).ToArray();
        }
        public string Context(){return String.Join("\n",Query("SELECT role,body FROM (SELECT id,role,body FROM items WHERE kind='chat' ORDER BY id DESC LIMIT 10) ORDER BY id").Select(r=>r[0]+": "+r[1].Substring(0,Math.Min(1000,r[1].Length))));}
        public string Memory(){return String.Join("\n",Query("SELECT body FROM items WHERE kind='memory' ORDER BY id DESC LIMIT 20").Select(r=>r[0]));}
        public void Dispose(){lock(sync){if(db!=IntPtr.Zero){sqlite3_close(db);db=IntPtr.Zero;}}}
    }
    internal static class Keys {
        [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)] struct Credential {
            public uint Flags,Type;public string Target,Comment;public System.Runtime.InteropServices.ComTypes.FILETIME LastWritten;
            public uint Size;public IntPtr Blob;public uint Persist,Attributes;public IntPtr Attribute;public string Alias,User;
        }
        [DllImport("advapi32",CharSet=CharSet.Unicode,SetLastError=true)] static extern bool CredWriteW(ref Credential value,uint flags);
        [DllImport("advapi32",CharSet=CharSet.Unicode,SetLastError=true)] static extern bool CredReadW(string target,uint type,uint flags,out IntPtr value);
        [DllImport("advapi32",CharSet=CharSet.Unicode,SetLastError=true)] static extern bool CredDeleteW(string target,uint type,uint flags);
        [DllImport("advapi32")] static extern void CredFree(IntPtr p);
        static string Target(string p){if(!Providers.Names.Contains(p)||p=="local")throw new ArgumentException("Sağlayıcı geçersiz.");return "AdaStudio/"+p;}
        public static string Read(string p){
            IntPtr raw;if(!CredReadW(Target(p),1,0,out raw)){if(Marshal.GetLastWin32Error()==1168)return "";throw new InvalidOperationException("Windows Kimlik Bilgisi Yöneticisi açılamadı.");}
            try{var c=(Credential)Marshal.PtrToStructure(raw,typeof(Credential));return Marshal.PtrToStringUni(c.Blob,(int)c.Size/2)??"";}finally{CredFree(raw);}
        }
        public static void Save(string p,string key){
            if(key.Length>1024||key.Contains("\n")||key.Contains("\r"))throw new ArgumentException("Anahtar biçimi geçersiz.");
            var data=Marshal.StringToCoTaskMemUni(key);try{var c=new Credential{Type=1,Target=Target(p),Size=(uint)key.Length*2,Blob=data,Persist=2,User="Ada"};
                if(!CredWriteW(ref c,0))throw new InvalidOperationException("Anahtar Windows hesabına kaydedilemedi.");}
            finally{Marshal.ZeroFreeCoTaskMemUnicode(data);}
        }
        public static void Forget(string p){if(!CredDeleteW(Target(p),1,0)&&Marshal.GetLastWin32Error()!=1168)throw new InvalidOperationException("Anahtar kaldırılamadı.");}
    }
}
