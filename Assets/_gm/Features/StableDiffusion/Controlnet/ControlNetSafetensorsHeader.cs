using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Newtonsoft.Json.Linq;

namespace spz {

	/// <summary>
	/// Reads only the safetensors JSON header (tensor names). Does not load weights.
	/// Mirrors how Forge Neo <c>try_build_from_state_dict</c> branches on keys.
	/// </summary>
	public static class ControlNetSafetensorsHeader {
	    public const int MaxHeaderBytes = 8 * 1024 * 1024;

	    public static bool TryReadTensorNames(string absolutePath, out List<string> names, out string failReason){
	        names = null;
	        failReason = "";
	        if (string.IsNullOrEmpty(absolutePath) || !File.Exists(absolutePath)){
	            failReason = "missing";
	            return false;
	        }
	        try {
	            using (var fs = File.Open(absolutePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite)){
	                if (fs.Length < 10){
	                    failReason = "too_small";
	                    return false;
	                }
	                var lenBuf = new byte[8];
	                if (fs.Read(lenBuf, 0, 8) != 8){
	                    failReason = "len_read";
	                    return false;
	                }
	                if (!BitConverter.IsLittleEndian)
	                    Array.Reverse(lenBuf);
	                ulong headerLenU = BitConverter.ToUInt64(lenBuf, 0);
	                if (headerLenU < 2 || headerLenU > (ulong)MaxHeaderBytes){
	                    failReason = "header_len";
	                    return false;
	                }
	                int headerLen = (int)headerLenU;
	                var jsonBuf = new byte[headerLen];
	                int got = 0;
	                while (got < headerLen){
	                    int n = fs.Read(jsonBuf, got, headerLen - got);
	                    if (n <= 0){
	                        failReason = "header_trunc";
	                        return false;
	                    }
	                    got += n;
	                }
	                var jo = JObject.Parse(Encoding.UTF8.GetString(jsonBuf));
	                var list = new List<string>(jo.Count);
	                foreach (var p in jo.Properties()){
	                    if (string.Equals(p.Name, "__metadata__", StringComparison.Ordinal))
	                        continue;
	                    list.Add(p.Name);
	                }
	                if (list.Count == 0){
	                    failReason = "no_tensors";
	                    return false;
	                }
	                names = list;
	                return true;
	            }
	        } catch (Exception){
	            failReason = "parse";
	            return false;
	        }
	    }

	    /// <summary>Tensor names plus the first shape dimension. Module files are small headers.</summary>
	    public static bool TryReadTensorIndex(string absolutePath, out List<string> names, out Dictionary<string, int> firstDim, out string failReason){
	        names = null;
	        firstDim = null;
	        failReason = "";
	        if (string.IsNullOrEmpty(absolutePath) || !File.Exists(absolutePath)){
	            failReason = "missing";
	            return false;
	        }
	        try {
	            using (var fs = File.Open(absolutePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite)){
	                if (fs.Length < 10){
	                    failReason = "too_small";
	                    return false;
	                }
	                var lenBuf = new byte[8];
	                if (fs.Read(lenBuf, 0, 8) != 8){
	                    failReason = "len_read";
	                    return false;
	                }
	                if (!BitConverter.IsLittleEndian)
	                    Array.Reverse(lenBuf);
	                ulong headerLenU = BitConverter.ToUInt64(lenBuf, 0);
	                if (headerLenU < 2 || headerLenU > (ulong)MaxHeaderBytes){
	                    failReason = "header_len";
	                    return false;
	                }
	                int headerLen = (int)headerLenU;
	                var jsonBuf = new byte[headerLen];
	                int got = 0;
	                while (got < headerLen){
	                    int n = fs.Read(jsonBuf, got, headerLen - got);
	                    if (n <= 0){
	                        failReason = "header_trunc";
	                        return false;
	                    }
	                    got += n;
	                }
	                var jo = JObject.Parse(Encoding.UTF8.GetString(jsonBuf));
	                var list = new List<string>(jo.Count);
	                var dims = new Dictionary<string, int>(jo.Count, StringComparer.Ordinal);
	                foreach (var p in jo.Properties()){
	                    if (string.Equals(p.Name, "__metadata__", StringComparison.Ordinal))
	                        continue;
	                    list.Add(p.Name);
	                    var shape = p.Value?["shape"] as JArray;
	                    if (shape != null && shape.Count > 0 && shape[0].Type == JTokenType.Integer)
	                        dims[p.Name] = shape[0].Value<int>();
	                }
	                if (list.Count == 0){
	                    failReason = "no_tensors";
	                    return false;
	                }
	                names = list;
	                firstDim = dims;
	                return true;
	            }
	        } catch (Exception){
	            failReason = "parse";
	            return false;
	        }
	    }
	}
}
