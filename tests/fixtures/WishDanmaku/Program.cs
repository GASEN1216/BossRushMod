using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text.Encodings.Web;
using System.Text.Json;
using UnityEngine;
using UnityEngine.Networking;

namespace BossRush
{
    public static partial class WishFountainService
    {
        private static void Check(bool condition, string message)
        {
            if (!condition) throw new Exception(message);
        }

        // 独立写出器使用 \" 编码引号。反斜杠出现在引号、字段结尾两处，分别形成奇数和偶数串。
        private static string Response(IEnumerable<string> values)
        {
            var items = values.Select((text, i) => new { fields = new { 心愿内容 = text, 时间 = "T" + i } });
            return JsonSerializer.Serialize(new { code = 0, data = new { items } },
                new JsonSerializerOptions { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping });
        }

        private static void Reply(IEnumerator routine, string method, string body, long status,
                                  UnityWebRequest.Result result)
        {
            Check(routine.MoveNext(), method + " never sent");
            var request = routine.Current as UnityWebRequest;
            Check(request != null && request.method == method, "wrong request verb");
            request.responseCode = status;
            request.result = result;
            request.downloadHandler = body == null ? null : new DownloadHandlerBuffer { text = body };
            Check(!routine.MoveNext(), "unexpected retry or extra yield");
        }

        private static void Fetch(string body, string[] expected, string label, long status = 200,
                                  UnityWebRequest.Result result = UnityWebRequest.Result.Success)
        {
            int success = 0, failure = 0;
            List<string> received = null;
            danmakuFetchSuccessWaiters = values => { success++; received = values; };
            danmakuFetchFailureWaiters = _ => failure++;
            Reply(FetchRecentWishesQueuedCore(), "GET", body, status, result);
            if (expected == null)
                Check(success == 0 && failure == 1 && !lastDanmakuFetchSucceeded, "GET must reject " + label);
            else
                Check(success == 1 && failure == 0 && lastDanmakuFetchSucceeded && received != null &&
                      received.OrderBy(x => x).SequenceEqual(expected.OrderBy(x => x)), "GET incorrect " + label);
        }

        private static void Submit(string body, bool expected, long status = 200)
        {
            Time.realtimeSinceStartup += 60;
            int success = 0, failure = 0;
            var routine = SendWish("星愿测试", true, () => success++, _ => failure++);
            Reply(routine, "POST", body, status, UnityWebRequest.Result.Success);
            Check(!IsSending && success == (expected ? 1 : 0) && success + failure == 1 &&
                  IsInCooldown() == expected, "POST response validation " + status + " " + body);
        }

        public static void Main()
        {
            var messages = new List<string> { "愿望 }],{\"fields\":{\"心愿内容\":\"嵌套\"}} [🙂", "换行\n制表\t尾" };
            for (int i = 0; i <= 6; i++)
            {
                string slashes = new string('\\', i);
                messages.Add("引号" + slashes + "\"后文");
                messages.Add("末尾" + slashes);
            }
            string body = Response(messages);
            var records = ParseWishRecordsFromResponse(BossRushJsonParser.ParseOrNull(body));
            Check(records != null && records.Count == messages.Count, "escaped record count");
            for (int i = 0; i < messages.Count; i++)
                Check(records[i].content == messages[i] && records[i].time == "T" + i, "escaped record " + i);
            Fetch(body, messages.ToArray(), "escaped records");
            string empty = Response(Array.Empty<string>());
            Fetch(empty, Array.Empty<string>(), "empty array");
            Fetch(Response(new[] { null, " ", "  一条  " }), new[] { "一条" }, "mixed rows");
            Fetch(Response(new[] { null, " " }), null, "all invalid rows");
            var limit = ParseWishRecordsFromResponse(BossRushJsonParser.ParseOrNull(Response(Enumerable.Repeat("满", 500))));
            Check(limit != null && limit.Count == 500, "500 rows accepted");
            Fetch(Response(Enumerable.Repeat("超限", 501)), null, "oversized array");
            Fetch(null, null, "missing download handler");
            Fetch(empty, null, "transport failure", 200, UnityWebRequest.Result.ConnectionError);
            Fetch(empty, null, "HTTP 503", 503);
            Fetch(empty.Replace("\"code\":0", "\"code\":1"), null, "application error");
            Fetch(empty.Replace("\"code\":0", "\"code\":\"0\""), null, "wrong code type");
            Fetch("{\"data\":{\"items\":[]}}", null, "missing code");
            Fetch("{\"code\":0,\"data\":{\"items\":{}}}", null, "items object");
            Fetch("{\"code\":0,\"data\":{}}", null, "missing items");
            Fetch("{\"code\":0,\"data\":{\"items\":null}}", null, "null items");
            Fetch("{\"code\":0,\"items\":[]}", null, "wrong nesting");
            Fetch(body.Substring(0, body.Length - 1), null, "truncated response");
            Fetch(body + "garbage", null, "trailing data");
            Fetch(body.Replace("换行", "\\q"), null, "invalid escape");
            Submit("{\"code\":0,\"ok\":true}", true);
            Submit("{\"code\":0,\"ok\":true}", false, 429);
            Submit("{\"code\":1,\"ok\":true}", false);
            Submit("{\"code\":0,\"ok\":\"true\"}", false);
            Submit("{\"code\":0,\"ok\":false}", false);
            Submit("{\"code\":0}", false);
            Console.WriteLine("PASS WishDanmaku production GET and POST");
        }
    }
}
