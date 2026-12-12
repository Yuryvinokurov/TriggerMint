using System;
using System.IO;
using System.Text;
using System.Globalization;
using System.Collections.Generic;

namespace TriggerMint {
    internal sealed class Profile {
        internal readonly string Name,Exe;
        internal readonly Feel Effect;
        internal readonly bool Preferred;
        internal Profile(string name,string exe,Feel effect,bool preferred) {
            if(!Valid(name,52) || !Valid(exe,128) || exe.Length<5 ||
                !exe.EndsWith(".exe",StringComparison.OrdinalIgnoreCase) ||
                exe.IndexOfAny(Path.GetInvalidFileNameChars())>=0 || exe[0]=='-' ||
                exe.Substring(0,exe.Length-4).Trim(' ','.').Length==0)
                throw new ArgumentException("Profile");
            Name=name; Exe=exe; Effect=effect; Preferred=preferred;
        }
        static bool Valid(string s,int max) {
            if(string.IsNullOrWhiteSpace(s)||s.Length>max||s!=s.Trim())return false;
            foreach(char c in s)
                if(char.IsControl(c)||char.GetUnicodeCategory(c)==UnicodeCategory.Format||
                   c=='\u2028'||c=='\u2029'||char.IsSurrogate(c))return false;
            return true;
        }
        internal bool Matches(string exe) {return string.Equals(Exe,exe,StringComparison.OrdinalIgnoreCase);}
        internal Profile With(Feel f,bool preferred){return new Profile(Name,Exe,f,preferred);}
        public override string ToString(){return Name+"   "+Exe;}
    }

    internal sealed class Catalog {
        internal const int Limit=256;
        internal bool Russian=CultureInfo.CurrentUICulture.TwoLetterISOLanguageName=="ru";
        internal bool Off;
        internal int Selected;
        internal readonly List<Profile> Rows=new List<Profile>{
            new Profile("Red Dead Redemption 2","RDR2.exe",Feel.West,true),
            new Profile("HITMAN","HITMAN3.exe",Feel.Hit,true)
        };
        internal Profile Current {get{return Rows[Selected];}}
        internal void Prefer(int i) {
            for(int j=0;j<Rows.Count;j++) {
                Profile p=Rows[j];
                if(p.Matches(Rows[i].Exe) && p.Preferred!=(i==j))Rows[j]=p.With(p.Effect,i==j);
            }
        }
        internal void Repair(string exe) {
            int first=-1;
            for(int j=0;j<Rows.Count;j++) if(Rows[j].Matches(exe)) {
                if(Rows[j].Preferred)return;
                if(first<0)first=j;
            }
            if(first>=0)Prefer(first);
        }
        internal void Put(int index,Profile p) {
            if(index<0)index=Rows.Count;
            if(index<2 || index>Rows.Count || index>=Limit)throw new ArgumentException();
            for(int i=0;i<Rows.Count;i++)
                if(i!=index && string.Equals(Rows[i].Name,p.Name,StringComparison.OrdinalIgnoreCase))
                    throw new ArgumentException("Duplicate");
            string old=index<Rows.Count?Rows[index].Exe:null;
            if(old==null)Rows.Add(p); else Rows[index]=p;
            Selected=index;
            if(p.Preferred)Prefer(index);
            if(old!=null)Repair(old);
            Repair(p.Exe);
        }
        internal void Remove(int i) {
            if(i<2||i>=Rows.Count)throw new ArgumentException();
            string exe=Rows[i].Exe;
            Rows.RemoveAt(i);
            Selected=Math.Min(i,Rows.Count-1);
            Repair(exe);
        }
        // Plain UTF-8 data. Custom names and basenames only, no executable paths.
        static readonly Encoding Utf8=new UTF8Encoding(false,true);
        static Catalog Read(string file) {
            if(new FileInfo(file).Length>262144)throw new InvalidDataException();
            string[] lines=File.ReadAllLines(file,Utf8);
            if(lines.Length<3||lines.Length>Limit+1)throw new InvalidDataException();
            var c=new Catalog();
            string[] h=lines[0].Split('\t');
            int selected;
            if(h.Length!=4||h[0]!="TM2"||(h[1]!="ru"&&h[1]!="en")||(h[2]!="0"&&h[2]!="1")||
               !int.TryParse(h[3],NumberStyles.None,CultureInfo.InvariantCulture,out selected)||
               selected<0||selected>=lines.Length-1)throw new InvalidDataException();
            c.Russian=h[1]=="ru"; c.Off=h[2]=="1";c.Selected=selected;
            var names=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var active=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for(int i=0;i<lines.Length-1;i++) {
                string[] x=lines[i+1].Split('\t');
                if(x.Length!=4 || !names.Add(x[0]) || x[2].Length!=3 || (x[3]!="0"&&x[3]!="1"))
                    throw new InvalidDataException();
                int l=x[2][0]-48,r=x[2][1]-48,s=x[2][2]-48;
                if(l<0||l>6||r<0||r>7||s<2||s>6)throw new InvalidDataException();
                var p=new Profile(x[0],x[1],new Feel(l,r,s),x[3]=="1");
                if(p.Preferred&&!active.Add(p.Exe))throw new InvalidDataException();
                if(i<2) {
                    if(p.Name!=c.Rows[i].Name||p.Exe!=c.Rows[i].Exe)throw new InvalidDataException();
                    c.Rows[i]=p;
                } else c.Rows.Add(p);
            }
            foreach(Profile p in c.Rows)if(!active.Contains(p.Exe))throw new InvalidDataException();
            return c;
        }
        internal static Catalog Load(string file,out bool warning) {
            warning=false;
            if(!File.Exists(file) && !File.Exists(file+".bak"))return new Catalog();
            foreach(string path in new[]{file,file+".bak"}) {
                try {return Read(path);}
                catch(Exception e) {
                    if(!(e is IOException || e is UnauthorizedAccessException || e is ArgumentException || e is InvalidDataException))throw;
                    warning=true;
                }
            }
            return new Catalog{Off=true};
        }
        internal bool Save(string file,bool recovered) {
            string temp=file+"."+Guid.NewGuid().ToString("N")+".tmp";
            try {
                Directory.CreateDirectory(Path.GetDirectoryName(file));
                using(var writer=new StreamWriter(temp,false,Utf8)) {
                    writer.WriteLine("TM2\t"+(Russian?"ru":"en")+"\t"+(Off?"1":"0")+"\t"+Selected.ToString(CultureInfo.InvariantCulture));
                    foreach(Profile p in Rows) {
                        Feel f=p.Effect;
                        writer.WriteLine(p.Name+"\t"+p.Exe+"\t"+f.L+f.R+f.Start+"\t"+(p.Preferred?"1":"0"));
                    }
                }
                if(File.Exists(file)) File.Replace(temp,file,recovered?file+"."+Guid.NewGuid().ToString("N")+".bad":file+".bak");
                else File.Move(temp,file);
                return true;
            }catch(IOException){}catch(UnauthorizedAccessException){}catch(ArgumentException){}
            finally {try {File.Delete(temp);}catch(IOException){}catch(UnauthorizedAccessException){}}
            return false;
        }
    }

    internal sealed class GamePicker {
        readonly Dictionary<string,int> choices=new Dictionary<string,int>(StringComparer.OrdinalIgnoreCase);
        readonly string previous;
        int best=int.MaxValue;
        internal string Result="";
        internal GamePicker(Profile[] profiles,string last) {
            previous=last;
            for(int i=0;i<profiles.Length;i++)if(profiles[i].Preferred)choices[profiles[i].Exe]=i;
        }
        internal void See(string name,bool focused) {
            int rank;
            if(!choices.TryGetValue(name,out rank))return;
            if(focused)rank=-2;
            else if(string.Equals(previous,name,StringComparison.OrdinalIgnoreCase))rank=-1;
            if(rank<best){best=rank;Result=name;}
        }
    }
}
