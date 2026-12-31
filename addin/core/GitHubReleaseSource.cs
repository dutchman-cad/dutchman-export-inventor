using System;
using System.IO;
using System.Net;
using System.Text;
using System.Threading;

namespace Dutchman.Export
{
    /// <summary>One anonymous GET, no redirects, cookies, credentials, or identifying query parameters.</summary>
    public sealed class GitHubReleaseSource : IReleaseSource
    {
        public const string UserAgent = "dutchman-export-inventor";
        public const string LatestUrl = "https://api.github.com/repos/dutchman-cad/dutchman-export-inventor/releases/latest";
        public const string PreviewUrl = "https://api.github.com/repos/dutchman-cad/dutchman-export-inventor/releases?per_page=20";
        public const int TimeoutMilliseconds = 3000;

        public string Ask(bool previews)
        {
            // .NET 4.5 hosts can default to older TLS versions. Add TLS 1.2 without removing the host's choices.
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            var request = (HttpWebRequest)WebRequest.Create(previews ? PreviewUrl : LatestUrl);
            request.UserAgent = UserAgent;
            request.AllowAutoRedirect = false;
            request.Credentials = null;
            request.UseDefaultCredentials = false;
            request.Timeout = TimeoutMilliseconds;
            request.ReadWriteTimeout = TimeoutMilliseconds;
            // Bound the whole response, including a server that keeps sending a few bytes at a time.
            using (var deadline = new Timer(_ => request.Abort(), null, TimeoutMilliseconds, Timeout.Infinite))
            using (var response = (HttpWebResponse)request.GetResponse())
            {
                if (response.StatusCode != HttpStatusCode.OK || response.ContentLength > ReleaseAnswer.Limit) return null;
                using (Stream stream = response.GetResponseStream())
                using (var bytes = new MemoryStream())
                {
                    byte[] buffer = new byte[4096];
                    int count;
                    while ((count = stream.Read(buffer, 0, buffer.Length)) != 0)
                    {
                        if (bytes.Length + count > ReleaseAnswer.Limit) return null;
                        bytes.Write(buffer, 0, count);
                    }
                    return new UTF8Encoding(false, true).GetString(bytes.ToArray());
                }
            }
        }
    }
}
