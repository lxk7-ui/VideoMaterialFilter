using System;
using System.IO;
using System.Net;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace SucaiShaixuan
{
    // The AI key for 判断词义: Windows DPAPI (current user) in AI密钥.dat next to the exe, never in 设置.ini.
    // The engine (shaixuan.py, load_ai_key) decrypts it the same way. Only this Windows user on this PC can
    // read it; a copied folder on another PC needs the key entered again.
    internal static class AiKey
    {
        public static string PathOf { get { return Path.Combine(Paths.AppDir, "AI密钥.dat"); } }

        public static bool Exists { get { return File.Exists(PathOf); } }

        public static void Save(string key)
        {
            byte[] blob = Protect(Encoding.UTF8.GetBytes(key.Trim()), true);
            string tmp = PathOf + ".tmp";
            File.WriteAllBytes(tmp, blob);
            if (File.Exists(PathOf)) File.Delete(PathOf);
            File.Move(tmp, PathOf);
        }

        public static string Load()
        {
            if (!Exists) return "";
            return Encoding.UTF8.GetString(Protect(File.ReadAllBytes(PathOf), false)).Trim();
        }

        public static void Delete()
        {
            if (Exists) File.Delete(PathOf);
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct Blob
        {
            public int Size;
            public IntPtr Data;
        }

        [DllImport("crypt32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern bool CryptProtectData(ref Blob input, string description, IntPtr entropy, IntPtr reserved, IntPtr prompt, int flags, ref Blob output);

        [DllImport("crypt32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern bool CryptUnprotectData(ref Blob input, IntPtr description, IntPtr entropy, IntPtr reserved, IntPtr prompt, int flags, ref Blob output);

        [DllImport("kernel32.dll")]
        private static extern IntPtr LocalFree(IntPtr mem);

        private static byte[] Protect(byte[] data, bool protect)
        {
            var input = new Blob { Size = data.Length, Data = Marshal.AllocHGlobal(Math.Max(1, data.Length)) };
            var output = new Blob();
            try
            {
                Marshal.Copy(data, 0, input.Data, data.Length);
                const int NoUi = 0x1;
                bool ok = protect ? CryptProtectData(ref input, "Bxe", IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, NoUi, ref output)
                                  : CryptUnprotectData(ref input, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, NoUi, ref output);
                if (!ok) throw new IOException(protect ? "密钥存不进去" : "密钥解不开（换了电脑或 Windows 用户？重新填一次）");
                var result = new byte[output.Size];
                Marshal.Copy(output.Data, result, 0, output.Size);
                return result;
            }
            finally
            {
                Marshal.FreeHGlobal(input.Data);
                if (output.Data != IntPtr.Zero) LocalFree(output.Data);
            }
        }

        // 测试: one tiny question to the endpoint. Returns null when it worked, else a reason a person can read.
        // Same request shape as SenseJudge in shaixuan.py (OpenAI-compatible /chat/completions).
        public static Task<string> TestAsync(string url, string model, string key)
        {
            return Task.Run(() =>
            {
                // Through the system proxy first; when that proxy is not running (a local proxy app closed),
                // straight to the server once more, like the engine does.
                string first = Send(url, model, key, false);
                if (first == null || !first.StartsWith(NoReply)) return first;
                string direct = Send(url, model, key, true);
                return direct == null || !direct.StartsWith(NoReply) ? direct : first.Substring(NoReply.Length);
            });
        }

        private const string NoReply = "";   // marks "no answer from the server at all" (worth a direct retry)

        private static string Send(string url, string model, string key, bool direct)
        {
                try
                {
                    ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
                    string u = (url ?? "").Trim().TrimEnd('/');
                    if (u.Length == 0) u = Rules.DefaultAiUrl;
                    if (!u.EndsWith("/chat/completions", StringComparison.OrdinalIgnoreCase)) u += "/chat/completions";
                    var js = new JavaScriptSerializer();
                    string body = js.Serialize(new
                    {
                        model = string.IsNullOrWhiteSpace(model) ? Rules.DefaultAiModel : model.Trim(),
                        messages = new object[] { new { role = "user", content = "只回答一个字：是" } },
                        temperature = 0,
                        max_tokens = 8,
                        stream = false
                    });
                    var req = (HttpWebRequest)WebRequest.Create(u);
                    req.Method = "POST";
                    req.ContentType = "application/json";
                    req.Headers["Authorization"] = "Bearer " + key.Trim();
                    if (direct) req.Proxy = null;
                    req.Timeout = 20000;
                    req.ReadWriteTimeout = 20000;
                    byte[] data = Encoding.UTF8.GetBytes(body);
                    using (var s = req.GetRequestStream()) s.Write(data, 0, data.Length);
                    using (var resp = (HttpWebResponse)req.GetResponse())
                    using (var sr = new StreamReader(resp.GetResponseStream(), Encoding.UTF8))
                    {
                        string text = sr.ReadToEnd();
                        return text.Contains("\"choices\"") ? null : "回答看不懂（接口地址对吗？）";
                    }
                }
                catch (WebException ex)
                {
                    var r = ex.Response as HttpWebResponse;
                    if (r != null)
                    {
                        switch ((int)r.StatusCode)
                        {
                            case 401: return "密钥不对";
                            case 402: return "账户余额不足";
                            case 403: return "没有权限";
                            case 404: return "接口地址或模型名不对";
                            case 429: return "请求太频繁，过一会儿再试";
                            default: return "服务器返回 " + (int)r.StatusCode;
                        }
                    }
                    return NoReply + (ex.Status == WebExceptionStatus.Timeout ? "连接超时" : "连不上：" + ex.Message);
                }
                catch (Exception ex)
                {
                    return "出错了：" + ex.Message;
                }
        }
    }
}
