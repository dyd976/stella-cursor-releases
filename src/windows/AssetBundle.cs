// SPDX-FileCopyrightText: 2026 hpopeky
// SPDX-License-Identifier: MIT
using System;
using System.IO;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;

namespace StellaCursor {
    // Offline packaging deters casual copying. The client necessarily has the key.
    // Each record uses encrypt-then-MAC. The authenticated name prevents swaps.
    internal static class AssetBundle {
        const int Limit=4194304+64;
        const string IndexName="index-v1";
        static byte[] Tag(string name,byte[] record,byte[] mac){
            byte[] label=Encoding.UTF8.GetBytes("Stella-v1/"+name+"\0");
            using(var h=new HMACSHA256(mac)){
                h.TransformBlock(label,0,label.Length,label,0);
                return h.ComputeHash(record,0,record.Length-32);
            }
        }
        static Aes Cipher(byte[] key){
            var aes=Aes.Create();
            aes.Mode=CipherMode.CBC;aes.Padding=PaddingMode.PKCS7;aes.Key=key;
            return aes;
        }
        struct Entry {internal int Offset,Length;}
        static readonly Dictionary<string,Entry> entries=ReadIndex();
        internal static IEnumerable<string> Names {get{return entries.Keys;}}
        internal static bool Has(string name){return entries.ContainsKey(name);}
        static Stream Bundle(){
            var stream=typeof(AssetBundle).Assembly.GetManifestResourceStream("Stella.Content");
            if(stream==null)throw new InvalidDataException("Missing content");
            return stream;
        }
        static Dictionary<string,Entry> ReadIndex(){
            var map=new Dictionary<string,Entry>(StringComparer.Ordinal);
            using(var stream=Bundle())
            using(var reader=new BinaryReader(stream)){
                if(stream.Length<68||stream.Length>int.MaxValue)throw new InvalidDataException();
                stream.Position=stream.Length-4;
                int start=reader.ReadInt32();
                if(start<=0||start>stream.Length-68)throw new InvalidDataException();
                stream.Position=start;
                byte[] data=Read(reader,IndexName,(int)stream.Length-4-start);
                try{
                    int offset=0;
                    using(var index=new BinaryReader(new MemoryStream(data,false))){
                        while(index.BaseStream.Position<index.BaseStream.Length){
                            string name=index.ReadString();int length=index.ReadInt32();
                            if(length<64||length>Limit||length>start-offset)throw new InvalidDataException();
                            map.Add(name,new Entry{Offset=offset,Length=length});
                            offset+=length;
                        }
                    }
                    if(offset!=start||map.Count==0)throw new InvalidDataException();
                }finally{Array.Clear(data,0,data.Length);}
            }
            return map;
        }
        static byte[] Read(BinaryReader input,string name,int length){
            if(length<64||length>Limit||length%16!=0)throw new InvalidDataException();
            var record=input.ReadBytes(length);
            if(record.Length!=length)throw new EndOfStreamException();
            var tag=Tag(name,record,BuildKeys.Mac);
            int diff=0;
            for(int i=0;i<tag.Length;i++)diff|=tag[i]^record[length-32+i];
            if(diff!=0)throw new InvalidDataException("Content authentication failed");
            using(var aes=Cipher(BuildKeys.Data)){
                byte[] iv=new byte[16];Buffer.BlockCopy(record,0,iv,0,16);
                using(var decrypt=aes.CreateDecryptor(BuildKeys.Data,iv))
                    return decrypt.TransformFinalBlock(record,16,length-48);
            }
        }
        // GDI+ needs the stream for the lifetime of its bitmap.
        sealed class AssetStream:MemoryStream {
            byte[] data;
            internal AssetStream(byte[] bytes):base(bytes,false){data=bytes;}
            protected override void Dispose(bool disposing){
                if(data!=null){Array.Clear(data,0,data.Length);data=null;}
                base.Dispose(disposing);
            }
        }
        internal static Stream Open(string name){
            Entry entry;
            if(!entries.TryGetValue(name,out entry))throw new FileNotFoundException(name);
            using(var stream=Bundle())
            using(var reader=new BinaryReader(stream)){
                stream.Position=entry.Offset;
                return new AssetStream(Read(reader,name,entry.Length));
            }
        }
    }
}
