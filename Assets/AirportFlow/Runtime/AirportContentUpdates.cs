using System;
using System.Collections;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

namespace AirportFlow
{
    internal sealed class AirportContentUpdates
    {
        private const string Channel = "https://raw.githubusercontent.com/zgfhzg/airport-control/main/Content/airport-content-v1.json";
        private static readonly UTF8Encoding Utf8 = new UTF8Encoding(false, true);
        private readonly SessionJournal journal;
        private int savedRevision;

        internal AirportLiveContent Current { get; } = AirportLiveContent.BuiltIn;
        internal bool Checking { get; private set; }
        internal string Status { get; private set; }

        internal AirportContentUpdates(string directory)
        {
            journal = new SessionJournal(Path.Combine(directory, "Content"));
            string saved = journal.Load(text => Parse(text) != null);
            if (saved != null) Current = Parse(saved) ?? Current;
            savedRevision = Current.revision;
            Status = Current.revision == 0 ? "Built-in content." : "Content revision " + Current.revision + ".";
        }

        internal IEnumerator Check()
        {
            if (Checking) yield break;
            Checking = true;
            Status = "Checking for content updates…";
            try
            {
                using (var request = new UnityWebRequest(Channel, UnityWebRequest.kHttpVerbGET))
                {
                    var download = new ContentDownload();
                    request.downloadHandler = download;
                    request.redirectLimit = 0;
                    request.timeout = 12;
                    yield return request.SendWebRequest();
                    if (request.result != UnityWebRequest.Result.Success)
                    {
                        Status = "Could not download an update. Current content is still available.";
                        yield break;
                    }

                    string text = download.Read();
                    var candidate = Parse(text);
                    if (candidate == null)
                        Status = "This update was invalid or needs a newer app.";
                    else if (candidate.revision <= savedRevision)
                        Status = savedRevision != Current.revision ? "Update already saved. Reopen the app to apply it." :
                            "Content is up to date.";
                    else if (journal.Store(text))
                    {
                        savedRevision = candidate.revision;
                        Status = "Update saved. Reopen Airport Flow to apply it.";
                    }
                    else
                        Status = "Could not save the update. Please try again.";
                }
            }
            finally { Checking = false; }
        }

        private static AirportLiveContent Parse(string text)
        {
            if (string.IsNullOrEmpty(text) || text.Length > AirportLiveContent.MaxBytes) return null;
            try
            {
                var content = JsonUtility.FromJson<AirportLiveContent>(text);
                return content != null && content.IsValid() ? content : null;
            }
            catch (ArgumentException) { return null; }
        }

        private sealed class ContentDownload : DownloadHandlerScript
        {
            private readonly byte[] bytes = new byte[AirportLiveContent.MaxBytes];
            private int used;

            internal ContentDownload() : base(new byte[2048]) { }

            protected override bool ReceiveData(byte[] data, int dataLength)
            {
                if (dataLength == 0) return true;
                if (data == null || dataLength < 0 || dataLength > data.Length || dataLength > bytes.Length - used) return false;
                Buffer.BlockCopy(data, 0, bytes, used, dataLength);
                used += dataLength;
                return true;
            }

            internal string Read()
            {
                try { return Utf8.GetString(bytes, 0, used); }
                catch (DecoderFallbackException) { return null; }
            }
        }
    }
}
