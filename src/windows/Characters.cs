// SPDX-FileCopyrightText: 2026 hpopeky
// SPDX-License-Identifier: MIT
using System;
using System.IO;
using System.Drawing;
using System.Collections.Generic;
using System.Web.Script.Serialization;

[assembly: System.Reflection.AssemblyTitle("Stella Cursor")]
[assembly: System.Reflection.AssemblyCompany("Hpopeky")]
[assembly: System.Reflection.AssemblyCopyright("© Hpopeky · Character rights belong to their respective owners")]
[assembly: System.Reflection.AssemblyDescription("Stella Cursor · Unofficial fan project")]
[assembly: System.Runtime.InteropServices.DefaultDllImportSearchPaths(System.Runtime.InteropServices.DllImportSearchPath.System32)]
[assembly: System.Reflection.AssemblyVersion("0.66.0")]
[assembly: System.Reflection.AssemblyProduct("Stella Cursor")]

namespace StellaCursor {
    internal static class Assets {
        static string Name(string path){
            string root=AppDomain.CurrentDomain.BaseDirectory;
            string full=Path.GetFullPath(path);
            if(!full.StartsWith(root,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException();
            string name=full.Substring(root.Length).Replace((char)92,'/');
            return name;
        }
        internal static string[] Folders(string root){
            var dirs=new List<string>();
            foreach(string name in AssetBundle.Names){
                string[] parts=name.Split('/');
                if(parts.Length==3&&parts[0]=="assets"&&parts[2]=="character.json")
                    dirs.Add(Path.Combine(root,parts[1]));
            }
            return dirs.ToArray();
        }
        internal static bool Exists(string path){return AssetBundle.Has(Name(path));}
        internal static Stream Open(string path){
            return AssetBundle.Open(Name(path));
        }
        internal static string Text(string path){
            using(var stream=Open(path)){
                if(stream.Length>1048576)throw new InvalidDataException("Asset metadata too large");
                using(var reader=new StreamReader(stream))return reader.ReadToEnd();
            }
        }
        internal static byte[] Audio(string path){
            if(!Exists(path))return null;
            using(var stream=Open(path)){
                if(stream.Length<46||stream.Length>480044)return null;
                using(var reader=new BinaryReader(stream))return reader.ReadBytes((int)stream.Length);
            }
        }
    }

    public sealed class Character {
        public string id, name, tail, fanName;
        public bool bakedTail;
        public Dictionary<string,int[]> tailFrames;
        internal string TailFor(string key,int row,int col){
            if(tailFrames==null)return tail;
            int[] frames;
            return tailFrames.TryGetValue(key,out frames)&&Array.IndexOf(frames,row*Layout[key][1]+col)>=0?tail:null;
        }
        public int generation;
        public double scale=1;
        public float[] roll;
        internal string Folder;
        internal static readonly Dictionary<string,int[]> Layout=new Dictionary<string,int[]> {
            {"walk",new[]{4,4}},{"run",new[]{4,4}},{"rest",new[]{4,4}},{"gesture",new[]{4,4}},
            {"life",new[]{4,4}},{"tumble",new[]{4,4}},{"type",new[]{4,4}},{"tap",new[]{2,5}},
            {"both",new[]{1,4}},{"effort",new[]{2,4}},{"carry",new[]{1,8}},{"impact",new[]{1,8}},
            {"play",new[]{1,8}},{"write",new[]{1,6}},{"turn",new[]{1,6}},{"brake",new[]{1,6}},
            {"load",new[]{1,6}},{"volume",new[]{1,6}},{"fan",new[]{2,4}},{"bond",new[]{2,4}}
        };
        internal static Character Read(string dir) {
            var c=new JavaScriptSerializer().Deserialize<Character>(Assets.Text(Path.Combine(dir,"character.json")));
            if(c==null||c.id!=Path.GetFileName(dir)||String.IsNullOrWhiteSpace(c.name)||c.name.Length>32||String.IsNullOrWhiteSpace(c.fanName)||c.fanName.Length>32||
                (c.roll!=null&&(c.roll.Length!=12||Array.Exists(c.roll,delegate(float a){return !(Math.Abs(a)<=180);})))||
                !(c.scale>=.75&&c.scale<=1.25))throw new InvalidDataException("Invalid character.json");
            if(c.tailFrames!=null)foreach(var item in c.tailFrames){
                int[] grid;
                if(!Layout.TryGetValue(item.Key,out grid)||item.Value==null||
                   Array.Exists(item.Value,i=>i<0||i>=grid[0]*grid[1]))
                    throw new InvalidDataException("Invalid tailFrames: "+item.Key);
            }
            c.Folder=dir;
            return c;
        }
        internal static List<Character> Discover(string root,List<string> errors){
            var list=new List<Character>();
            foreach(string dir in Assets.Folders(root)){
                if(!Assets.Exists(Path.Combine(dir,"character.json")))continue;
                try{
                    Character c=Read(dir);
                    foreach(string key in Layout.Keys)
                        foreach(string ext in new[]{".png",".json"})
                            if(!Assets.Exists(Path.Combine(dir,key+ext)))throw new FileNotFoundException(key+ext);
                    list.Add(c);
                }catch(Exception e){errors.Add(Path.GetFileName(dir)+" · "+e.Message);}
            }
            list.Sort(delegate(Character a,Character b){int g=a.generation.CompareTo(b.generation);
                return g==0?String.CompareOrdinal(a.id,b.id):g;});
            if(list.Count==0)throw new InvalidDataException("No character packs. "+String.Join(", ",errors));
            return list;
        }
        internal static void Validate(string key,Atlas a,bool metadataOnly=false){
            int[] grid=key=="reach"?new[]{2,5}:Layout[key];AtlasInfo info=a.Info;
            if(info==null||info.rows==null||info.units==null||info.rows.Length!=grid[0]||info.units.Length!=grid[0])
                throw new InvalidDataException(key+" rows");
            for(int r=0;r<grid[0];r++){
                if(info.rows[r]==null||info.rows[r].Length!=grid[1]||!(info.units[r]>0&&info.units[r]<=4))
                    throw new InvalidDataException(key+" row "+r);
                foreach(Cel f in info.rows[r]){
                    if(f==null||f.x<0||f.y<0||f.w<=0||f.h<=0||(!metadataOnly&&(f.x>a.Picture.Width-f.w||f.y>a.Picture.Height-f.h))||
                       f.ax<0||f.ax>f.w||f.ay<0||f.ay>1.25*f.h||f.hx<0||f.hy<0||f.hx>f.w||f.hy>f.h||
                       Math.Max(f.w,f.h)*info.units[r]>220)
                        throw new InvalidDataException(key+" frame bounds/anchor "+r);
                }
            }
        }
    }
}
