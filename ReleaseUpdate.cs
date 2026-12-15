using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace TypeBridgeApp
{
    internal sealed class ReleaseUpdate
    {
        internal const string ApiUrl = "https://api.github.com/repos/Ryan119911/TypeBridge/releases/latest";
        internal const string ReleasesUrl = "https://github.com/Ryan119911/TypeBridge/releases/latest";
        internal const int MaxResponse = 1024 * 1024;
        internal string Tag;
        internal bool IsNewer;
        internal string PageUrl { get { return "https://github.com/Ryan119911/TypeBridge/releases/tag/" + Tag; } }

        private static Version ParseVersion(string value)
        {
            if (value == null || !Regex.IsMatch(value, @"\Av?[0-9]+\.[0-9]+\.[0-9]+(?:\.[0-9]+)?\z"))
                throw new InvalidDataException("版本号无效");
            Version version;
            if (!Version.TryParse(value.TrimStart('v'), out version))
                throw new InvalidDataException("版本号无效");
            return new Version(version.Major, version.Minor, version.Build, Math.Max(0, version.Revision));
        }

        internal static ReleaseUpdate Parse(string payload, string current)
        {
            Dictionary<string, object> data = new JavaScriptSerializer { MaxJsonLength = MaxResponse }
                .DeserializeObject(payload) as Dictionary<string, object>;
            if (data == null || !data.ContainsKey("draft") || !object.Equals(data["draft"], false)
                || !data.ContainsKey("prerelease") || !object.Equals(data["prerelease"], false))
                throw new InvalidDataException("未取得有效的正式版信息");
            object tag;
            if (!data.TryGetValue("tag_name", out tag) || !(tag is string))
                throw new InvalidDataException("发布信息缺少版本号");
            Version available = ParseVersion((string)tag);
            return new ReleaseUpdate { Tag = (string)tag, IsNewer = available > ParseVersion(current) };
        }

        internal static ReleaseUpdate Check(string current)
        {
            return Fetch(ApiUrl, current, 8000);
        }

        // Endpoint/timeout parameters allow deterministic local HTTP tests.
        internal static ReleaseUpdate Fetch(string endpoint, string current, int timeout)
        {
            ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072; // TLS 1.2 on Framework 4.x
            HttpWebRequest request = (HttpWebRequest)WebRequest.Create(endpoint);
            request.UserAgent = "TypeBridge/" + current;
            request.Accept = "application/vnd.github+json";
            request.Timeout = timeout;
            request.ReadWriteTimeout = timeout;
            using (WebResponse response = request.GetResponse())
            using (Stream stream = response.GetResponseStream())
            using (MemoryStream buffer = new MemoryStream())
            {
                byte[] chunk = new byte[4096];
                int count;
                while ((count = stream.Read(chunk, 0, chunk.Length)) > 0)
                {
                    if (buffer.Length + count > MaxResponse) throw new InvalidDataException("发布信息过大");
                    buffer.Write(chunk, 0, count);
                }
                return Parse(Encoding.UTF8.GetString(buffer.ToArray()), current);
            }
        }
    }
}
