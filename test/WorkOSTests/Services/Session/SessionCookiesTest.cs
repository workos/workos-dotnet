// @oagen-ignore-file
namespace WorkOSTests
{
    using System;
    using System.Collections;
    using System.Collections.Generic;
    using System.Diagnostics;
    using System.Globalization;
    using System.IO;
    using System.Linq;
    using System.Security.Cryptography;
    using System.Text;
    using System.Text.Json;
    using WorkOS;
    using Xunit;

    public class SessionCookiesTest
    {
        private const string LightCharacters = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789-_.";
        private const string NameCharacters = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789!#&'*+-.^_`|~";
        private const string Base64Characters = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789+/=";
        private const string CookiePassword = "test-password-at-least-32-chars!";
        private const int NoTotalLimit = 1000000;
        private const int SampleCount = 600;

        private static readonly Lazy<Dictionary<string, JsonElement>> Cases =
            new Lazy<Dictionary<string, JsonElement>>(LoadCases);

        private static readonly Lazy<List<Sample>> Samples = new Lazy<List<Sample>>(MakeSamples);

        public static IEnumerable<object[]> SplitCaseIds() => CaseIds("split");

        public static IEnumerable<object[]> JoinCaseIds() => CaseIds("join");

        public static IEnumerable<object[]> NamesCaseIds() => CaseIds("names");

        public static IEnumerable<object[]> ScenarioCaseIds() => CaseIds("scenario");

        [Theory]
        [MemberData(nameof(SplitCaseIds))]
        public void SplitSessionCookie_GivesTheResultOfTheCase(string id)
        {
            var testCase = Cases.Value[id];
            var input = testCase.GetProperty("in");
            Func<SessionCookieSplitResult> split = () => Split(
                Text(input.GetProperty("name")),
                Text(input.GetProperty("value")),
                Names(input.GetProperty("existing_names")),
                input);

            if (testCase.TryGetProperty("error", out _))
            {
                Assert.ThrowsAny<ArgumentException>(split);
                return;
            }

            var result = split();
            var expect = testCase.GetProperty("expect");
            Assert.Equal(Pairs(expect.GetProperty("cookies")), result.Cookies);
            Assert.Equal(Names(expect.GetProperty("stale_names")), result.StaleNames);
        }

        [Theory]
        [MemberData(nameof(JoinCaseIds))]
        public void JoinSessionCookie_GivesTheResultOfTheCase(string id)
        {
            var testCase = Cases.Value[id];
            var input = testCase.GetProperty("in");
            var name = Text(input.GetProperty("name"));

            // Each container must give the same result: a list of pairs, a
            // sequence that the function can read one time only, and a
            // dictionary.
            var containers = new List<IEnumerable<KeyValuePair<string, string>>>();
            if (input.TryGetProperty("cookie_pairs", out var cookiePairs))
            {
                containers.Add(Pairs(cookiePairs));
                containers.Add(new OneTimeSequence<KeyValuePair<string, string>>(Pairs(cookiePairs)));
            }
            else if (input.GetProperty("cookies").ValueKind == JsonValueKind.Null)
            {
                containers.Add(null);
            }
            else
            {
                var pairs = Members(input.GetProperty("cookies"));
                containers.Add(pairs);
                containers.Add(new OneTimeSequence<KeyValuePair<string, string>>(pairs));
                containers.Add(new Dictionary<string, string>(pairs, StringComparer.Ordinal));
            }

            foreach (var cookies in containers)
            {
                if (testCase.TryGetProperty("error", out _))
                {
                    Assert.ThrowsAny<ArgumentException>(() => SessionCookies.JoinSessionCookie(name, cookies));
                }
                else
                {
                    Assert.Equal(Text(testCase.GetProperty("expect")), SessionCookies.JoinSessionCookie(name, cookies));
                }
            }
        }

        [Theory]
        [MemberData(nameof(NamesCaseIds))]
        public void SessionCookieNames_GivesTheResultOfTheCase(string id)
        {
            var testCase = Cases.Value[id];
            var input = testCase.GetProperty("in");
            var name = Text(input.GetProperty("name"));
            var existingNames = Names(input.GetProperty("existing_names"));

            if (testCase.TryGetProperty("error", out _))
            {
                Assert.ThrowsAny<ArgumentException>(() => SessionCookies.SessionCookieNames(name, existingNames));
                return;
            }

            Assert.Equal(Names(testCase.GetProperty("expect")), SessionCookies.SessionCookieNames(name, existingNames));
            Assert.Equal(
                Names(testCase.GetProperty("expect")),
                SessionCookies.SessionCookieNames(name, new OneTimeSequence<string>(existingNames)));
        }

        [Theory]
        [MemberData(nameof(ScenarioCaseIds))]
        public void Functions_GiveTheResultsOfTheScenario(string id)
        {
            var testCase = Cases.Value[id];
            var scenario = testCase.GetProperty("scenario");
            var expect = testCase.GetProperty("expect");
            var name = Text(scenario.GetProperty("name"));
            var startJar = Pairs(scenario.GetProperty("jar"));
            var newValue = Text(expect.GetProperty("join"));

            // Step 1: read the session of the start jar.
            Assert.Equal(Text(expect.GetProperty("join_before")), SessionCookies.JoinSessionCookie(name, startJar));

            // Step 2: split the new value.
            var result = Split(
                name,
                Text(scenario.GetProperty("value")),
                startJar.Select(pair => pair.Key).ToList(),
                scenario);
            Assert.Equal(Pairs(expect.GetProperty("cookies")), result.Cookies);
            Assert.Equal(Names(expect.GetProperty("stale_names")), result.StaleNames);

            // Step 3: write the cookies and do not delete the stale names.
            var jarWithoutDelete = Jar(startJar);
            Write(jarWithoutDelete, result.Cookies);
            AssertSameJar(Jar(Members(expect.GetProperty("jar_without_delete"))), jarWithoutDelete);
            Assert.Equal(newValue, SessionCookies.JoinSessionCookie(name, jarWithoutDelete));

            // Step 4: delete the stale names and write the cookies.
            var jarWithDelete = Jar(startJar);
            Delete(jarWithDelete, result.StaleNames);
            Write(jarWithDelete, result.Cookies);
            AssertSameJar(Jar(Members(expect.GetProperty("jar_with_delete"))), jarWithDelete);
            Assert.Equal(newValue, SessionCookies.JoinSessionCookie(name, jarWithDelete));

            // Step 5: the cookie names of the session are the written names.
            Assert.Equal(
                result.Cookies.Select(pair => pair.Key).OrderBy(key => key, StringComparer.Ordinal),
                SessionCookies.SessionCookieNames(name, jarWithDelete.Keys).OrderBy(key => key, StringComparer.Ordinal));

            // Step 6: the logout.
            foreach (var jar in new[] { jarWithoutDelete, jarWithDelete })
            {
                Delete(jar, SessionCookies.SessionCookieNames(name, jar.Keys.ToList()));
                AssertSameJar(Jar(Members(expect.GetProperty("jar_after_logout"))), jar);
                Assert.Null(SessionCookies.JoinSessionCookie(name, jar));
            }
        }

        [Fact]
        public void CaseFile_HasEachTypeOfCase()
        {
            Assert.Equal(608, SplitCaseIds().Count());
            Assert.Equal(515, JoinCaseIds().Count());
            Assert.Equal(121, NamesCaseIds().Count());
            Assert.Equal(42, ScenarioCaseIds().Count());
        }

        [Fact]
        public void Samples_HaveSessionsInOneCookieAndInChunks()
        {
            Assert.Equal(SampleCount, Samples.Value.Count);
            Assert.True(Samples.Value.Count(sample => sample.Result.Cookies.Count == 1) >= 200);
            Assert.True(Samples.Value.Count(sample => sample.Result.Cookies.Count == 3) >= 50);
            Assert.True(Samples.Value.Count(sample => sample.Result.Cookies.Count > 10) >= 50);
            Assert.True(Samples.Value.Count(sample => sample.Result.StaleNames.Count > 0) >= 400);
            Assert.True(Samples.Value.Count(sample => sample.StartJar.Count == 0) >= 30);
            Assert.True(Samples.Value.Count(sample => SessionCookies.JoinSessionCookie(sample.Name, sample.StartJar) != null) >= 300);
        }

        [Fact]
        public void SplitThenJoin_GivesTheValue()
        {
            foreach (var sample in Samples.Value)
            {
                Assert.Equal(sample.Value, SessionCookies.JoinSessionCookie(sample.Name, sample.Result.Cookies));
                Assert.Equal(sample.Value, SessionCookies.JoinSessionCookie(sample.Name, Jar(sample.Result.Cookies)));
                Assert.Equal(
                    sample.Value,
                    SessionCookies.JoinSessionCookie(sample.Name, sample.Result.Cookies.Reverse()));
            }
        }

        [Fact]
        public void JoinSessionCookie_GivesTheNewValue_WhenTheStaleCookiesStay()
        {
            foreach (var sample in Samples.Value)
            {
                var jar = Jar(sample.StartJar);
                Write(jar, sample.Result.Cookies);

                Assert.Equal(sample.Value, SessionCookies.JoinSessionCookie(sample.Name, jar));
            }
        }

        [Fact]
        public void SplitSessionCookie_StaleNames_CleanTheJar()
        {
            foreach (var sample in Samples.Value)
            {
                var jar = Jar(sample.StartJar);
                Delete(jar, sample.Result.StaleNames);
                Write(jar, sample.Result.Cookies);

                var written = sample.Result.Cookies.Select(pair => pair.Key).OrderBy(key => key, StringComparer.Ordinal);
                Assert.Equal(
                    written,
                    jar.Keys.Where(key => IsSessionCookieName(sample.Name, key)).OrderBy(key => key, StringComparer.Ordinal));
                Assert.Equal(
                    written,
                    SessionCookies.SessionCookieNames(sample.Name, jar.Keys).OrderBy(key => key, StringComparer.Ordinal));
                AssertSameJar(OtherCookies(sample.Name, Jar(sample.StartJar)), OtherCookies(sample.Name, jar));
                Assert.Equal(sample.Value, SessionCookies.JoinSessionCookie(sample.Name, jar));

                // A stale name is a cookie name of the session in the request
                // that the function does not write.
                Assert.Equal(
                    sample.StartJar
                        .Select(pair => pair.Key)
                        .Where(key => IsSessionCookieName(sample.Name, key))
                        .Except(sample.Result.Cookies.Select(pair => pair.Key)),
                    sample.Result.StaleNames);
            }
        }

        [Fact]
        public void SplitSessionCookie_Cookies_ObeyTheTwoSizes()
        {
            foreach (var sample in Samples.Value)
            {
                foreach (var cookie in sample.Result.Cookies)
                {
                    Assert.True(Size(cookie) <= sample.MaxCookieSize);
                }

                // The total size is the limit: one byte less gives the error.
                var totalSize = TotalSize(sample.Result.Cookies);
                var existingNames = sample.StartJar.Select(pair => pair.Key).ToList();
                var atTheLimit = SessionCookies.SplitSessionCookie(
                    sample.Name,
                    sample.Value,
                    existingNames,
                    totalSize,
                    sample.MaxCookieSize);
                Assert.Equal(sample.Result.Cookies, atTheLimit.Cookies);
                Assert.Equal(sample.Result.StaleNames, atTheLimit.StaleNames);
                Assert.ThrowsAny<ArgumentException>(() => SessionCookies.SplitSessionCookie(
                    sample.Name,
                    sample.Value,
                    existingNames,
                    totalSize - 1,
                    sample.MaxCookieSize));
            }
        }

        [Fact]
        public void SplitSessionCookie_AValueThatFits_GivesOneCookieWithTheValue()
        {
            foreach (var sample in Samples.Value)
            {
                var fits = Size(Pair(sample.Name, sample.Value)) <= sample.MaxCookieSize;

                Assert.Equal(fits, sample.Result.Cookies.Count == 1);
                if (fits)
                {
                    Assert.Equal(new[] { Pair(sample.Name, sample.Value) }, sample.Result.Cookies);
                }
                else
                {
                    var chunks = sample.Result.Cookies.Take(sample.Result.Cookies.Count - 1).ToList();
                    Assert.Equal(sample.Value, string.Concat(chunks.Select(pair => pair.Value)));
                    Assert.Equal(
                        Enumerable.Range(0, chunks.Count).Select(index => sample.Name + "_" + index),
                        chunks.Select(pair => pair.Key));
                    Assert.Equal(
                        Pair(sample.Name, "chunks-" + chunks.Count + "-" + Tag(Encoding.UTF8.GetBytes(sample.Value))),
                        sample.Result.Cookies[chunks.Count]);
                }
            }
        }

        [Fact]
        public void SessionCookieNames_Logout_RemovesTheSession()
        {
            foreach (var sample in Samples.Value)
            {
                var withoutDelete = Jar(sample.StartJar);
                Write(withoutDelete, sample.Result.Cookies);
                var withDelete = Jar(sample.StartJar);
                Delete(withDelete, sample.Result.StaleNames);
                Write(withDelete, sample.Result.Cookies);

                foreach (var jar in new[] { Jar(sample.StartJar), withoutDelete, withDelete })
                {
                    var before = Jar(jar);
                    Delete(jar, SessionCookies.SessionCookieNames(sample.Name, jar.Keys.ToList()));

                    Assert.Null(SessionCookies.JoinSessionCookie(sample.Name, jar));
                    Assert.DoesNotContain(jar.Keys, key => IsSessionCookieName(sample.Name, key));
                    AssertSameJar(OtherCookies(sample.Name, before), jar);
                }
            }
        }

        [Fact]
        public void JoinSessionCookie_HostileCookies_GiveNoExceptionAndNoLongRunTime()
        {
            var watch = Stopwatch.StartNew();
            var tag = Tag(Encoding.UTF8.GetBytes("abc"));

            // A marker with chunk cookies that are not there.
            Assert.Null(Join("s", Pair("s", "chunks-3-" + tag), Pair("s_0", "a"), Pair("s_2", "c")));
            Assert.Null(Join("s", Pair("s", "chunks-3-" + tag)));

            // A marker for 999 chunks with one chunk cookie.
            Assert.Null(Join("s", Pair("s", "chunks-999-" + tag), Pair("s_0", "abc")));

            // 10,000 chunk cookies with no head cookie.
            var orphans = Enumerable.Range(0, 10000).Select(index => Pair("s_" + index, "x")).ToList();
            Assert.Null(SessionCookies.JoinSessionCookie("s", orphans));
            Assert.Equal(10000, SessionCookies.SessionCookieNames("s", orphans.Select(pair => pair.Key)).Count);

            // 10,000 head cookies: the first one counts.
            var heads = Enumerable.Range(0, 10000).Select(index => Pair("s", "value" + index)).ToList();
            Assert.Equal("value0", SessionCookies.JoinSessionCookie("s", heads));

            // Very long names and values.
            var longName = new string('n', 1000000);
            var longValue = new string('v', 5000000);
            Assert.Equal(longValue, Join("s", Pair(longName, longValue), Pair("s", longValue)));
            Assert.Null(Join("s", Pair("s_" + new string('9', 1000000), longValue), Pair("s" + longName, longValue)));
            Assert.Null(Join("s", Pair("s", "chunks-2-" + tag), Pair("s_0", longValue), Pair("s_1", longValue)));
            Assert.Equal(
                new[] { "s_" + new string('9', 1000000) },
                SessionCookies.SessionCookieNames("s", new[] { "s_" + new string('9', 1000000), "s" + longName, longName }));

            // 999 large chunk cookies with an incorrect tag.
            var largeChunks = Enumerable.Range(0, 999).Select(index => Pair("s_" + index, new string('c', 10000))).ToList();
            largeChunks.Add(Pair("s", "chunks-999-" + tag));
            Assert.Null(SessionCookies.JoinSessionCookie("s", largeChunks));

            Assert.True(watch.Elapsed < TimeSpan.FromSeconds(30));
        }

        [Fact]
        public void JoinSessionCookie_ChunkCookiesWithNoHeadCookie_GiveNull()
        {
            foreach (var sample in Samples.Value.Where(sample => sample.Result.Cookies.Count > 1))
            {
                var chunks = sample.Result.Cookies.Take(sample.Result.Cookies.Count - 1).ToList();

                Assert.Null(SessionCookies.JoinSessionCookie(sample.Name, chunks));
                Assert.Null(SessionCookies.JoinSessionCookie(sample.Name, chunks.Append(Pair(sample.Name, string.Empty))));
                Assert.Null(SessionCookies.JoinSessionCookie(sample.Name, chunks.Append(Pair(sample.Name, null))));

                // A head cookie with a value that is not a marker counts,
                // and the function ignores the chunk cookies.
                Assert.Equal("plain", SessionCookies.JoinSessionCookie(sample.Name, chunks.Append(Pair(sample.Name, "plain"))));
                Assert.Equal("chunks-2", SessionCookies.JoinSessionCookie(sample.Name, chunks.Append(Pair(sample.Name, "chunks-2"))));
            }
        }

        [Theory]
        [InlineData("a.b", "aXb")]
        [InlineData(".*", "anything")]
        [InlineData(".+", "xy")]
        [InlineData("a+b", "aab")]
        [InlineData("a*", "aaa")]
        [InlineData("^s", "s")]
        [InlineData("a|b", "a")]
        [InlineData("a|b", "b")]
        [InlineData("s.", "s_")]
        [InlineData("s|", "s")]
        [InlineData("wos.session", "wos_session")]
        public void Functions_ReadTheNameAsPlainText(string name, string decoy)
        {
            var value = "NEWaNEWaNEWaNEWaNEWaNEWNEWb";

            // The size has space for the head cookie with a marker, and the
            // value does not fit in one cookie.
            var maxCookieSize = Weight(name) + 26;
            var startJar = new List<KeyValuePair<string, string>>
            {
                Pair(decoy, "decoy"),
                Pair(decoy + "_0", "decoy0"),
                Pair(decoy + "_1", "decoy1"),
                Pair(name + "_7", "stale"),
                Pair(name + "X", "other"),
            };

            var result = SessionCookies.SplitSessionCookie(
                name,
                value,
                startJar.Select(pair => pair.Key),
                NoTotalLimit,
                maxCookieSize);
            var jar = Jar(startJar);
            Delete(jar, result.StaleNames);
            Write(jar, result.Cookies);

            Assert.True(result.Cookies.Count > 2);
            Assert.Equal(new[] { name + "_7" }, result.StaleNames);
            Assert.Equal(value, SessionCookies.JoinSessionCookie(name, jar));
            Assert.Equal(
                result.Cookies.Select(pair => pair.Key).OrderBy(key => key, StringComparer.Ordinal),
                SessionCookies.SessionCookieNames(name, jar.Keys).OrderBy(key => key, StringComparer.Ordinal));
            Assert.Equal("decoy", jar[decoy]);
            Assert.Equal("decoy0", jar[decoy + "_0"]);

            // The decoy cookies are not a session of the name.
            Assert.Null(SessionCookies.JoinSessionCookie(name, startJar.Take(3)));
            Assert.Empty(SessionCookies.SessionCookieNames(name, startJar.Take(3).Select(pair => pair.Key)));
        }

        [Fact]
        public void JoinSessionCookie_BindsTheChunkCookiesToTheHeadCookie()
        {
            var checkedSamples = 0;
            foreach (var sample in Samples.Value.Where(sample => sample.Result.Cookies.Count > 2))
            {
                var cookies = sample.Result.Cookies;
                var head = cookies[cookies.Count - 1];
                var chunkCount = cookies.Count - 1;

                // The same chunk limits, and one character that is different.
                var otherValue = ChangeOneCharacter(sample.Value, sample.Value.Length / 2);
                var other = SessionCookies.SplitSessionCookie(
                    sample.Name,
                    otherValue,
                    Array.Empty<string>(),
                    NoTotalLimit,
                    sample.MaxCookieSize);
                Assert.Equal(cookies.Count, other.Cookies.Count);
                Assert.NotEqual(head, other.Cookies[chunkCount]);

                // The head cookie of one value with the chunk cookies of the
                // other value.
                Assert.Null(SessionCookies.JoinSessionCookie(sample.Name, other.Cookies.Take(chunkCount).Append(head)));
                Assert.Null(SessionCookies.JoinSessionCookie(
                    sample.Name,
                    cookies.Take(chunkCount).Append(other.Cookies[chunkCount])));

                // The chunk cookies of the two values together.
                for (var index = 0; index < chunkCount; index++)
                {
                    if (cookies[index].Value != other.Cookies[index].Value)
                    {
                        var jar = Jar(cookies);
                        jar[cookies[index].Key] = other.Cookies[index].Value;
                        Assert.Null(SessionCookies.JoinSessionCookie(sample.Name, jar));
                    }
                }

                // A correct count with an incorrect tag.
                var incorrectTag = Jar(cookies);
                incorrectTag[sample.Name] = "chunks-" + chunkCount + "-" + Tag(Encoding.UTF8.GetBytes(sample.Value + "x"));
                Assert.Null(SessionCookies.JoinSessionCookie(sample.Name, incorrectTag));

                // A correct tag with an incorrect count.
                var fewer = Jar(cookies);
                fewer[sample.Name] = "chunks-" + (chunkCount - 1) + "-" + Tag(Encoding.UTF8.GetBytes(sample.Value));
                Assert.Null(SessionCookies.JoinSessionCookie(sample.Name, fewer));
                var more = Jar(cookies);
                more[sample.Name] = "chunks-" + (chunkCount + 1) + "-" + Tag(Encoding.UTF8.GetBytes(sample.Value));
                more[sample.Name + "_" + chunkCount] = "x";
                Assert.Null(SessionCookies.JoinSessionCookie(sample.Name, more));

                // A chunk cookie that is not there, and one that is empty.
                var absent = Jar(cookies);
                absent.Remove(sample.Name + "_" + (chunkCount - 1));
                Assert.Null(SessionCookies.JoinSessionCookie(sample.Name, absent));
                var empty = Jar(cookies);
                empty[sample.Name + "_0"] = string.Empty;
                Assert.Null(SessionCookies.JoinSessionCookie(sample.Name, empty));

                // Two chunk cookies in the incorrect sequence.
                if (cookies[0].Value + cookies[1].Value != cookies[1].Value + cookies[0].Value)
                {
                    var exchanged = Jar(cookies);
                    exchanged[cookies[0].Key] = cookies[1].Value;
                    exchanged[cookies[1].Key] = cookies[0].Value;
                    Assert.Null(SessionCookies.JoinSessionCookie(sample.Name, exchanged));
                }

                checkedSamples++;
            }

            Assert.True(checkedSamples >= 200);
        }

        [Fact]
        public void DefaultMaxCookieSize_Is3936_AndIsTheDefaultOfSplit()
        {
            Assert.Equal(3936, SessionCookies.DefaultMaxCookieSize);

            // `wos_session=` has 12 bytes. A value of 3924 bytes fits.
            var fits = SessionCookies.SplitSessionCookie("wos_session", new string('a', 3924), Array.Empty<string>(), NoTotalLimit);
            var tooLarge = SessionCookies.SplitSessionCookie("wos_session", new string('a', 3925), Array.Empty<string>(), NoTotalLimit);

            Assert.Equal(new[] { Pair("wos_session", new string('a', 3924)) }, fits.Cookies);
            Assert.Equal(new[] { "wos_session_0", "wos_session_1", "wos_session" }, tooLarge.Cookies.Select(pair => pair.Key));
            Assert.Equal(3936, Size(tooLarge.Cookies[0]));
        }

        [Fact]
        public void Functions_WithASealedSession_GiveCookiesThatUnseal()
        {
            // The claims of a large access token make the sealed session
            // larger than one cookie.
            var accessToken = RandomText(new Generator(7), Base64Characters, 7000);
            var sealedSession = SessionService.SealSessionFromAuthResponse(accessToken, "refresh_token_value", CookiePassword);
            Assert.True(sealedSession.Length > 4096);

            var result = SessionCookies.SplitSessionCookie("wos_session", sealedSession, new[] { "wos_session", "theme" }, 16000);

            Assert.True(result.Cookies.Count > 2);
            Assert.Empty(result.StaleNames);
            Assert.All(result.Cookies, cookie => Assert.True(Size(cookie) <= SessionCookies.DefaultMaxCookieSize));
            Assert.All(result.Cookies, cookie => Assert.True(EncodedSize(cookie) <= SessionCookies.DefaultMaxCookieSize));
            Assert.True(TotalSize(result.Cookies) <= 16000);
            var joined = SessionCookies.JoinSessionCookie("wos_session", result.Cookies);
            Assert.Equal(sealedSession, joined);
            var session = SessionService.UnsealData(joined, CookiePassword);
            Assert.Equal(accessToken, session["access_token"]);
            Assert.Equal("refresh_token_value", session["refresh_token"]);

            // A small sealed session stays in one cookie with the same value.
            var smallSession = SessionService.SealSessionFromAuthResponse("access", "refresh", CookiePassword);
            var small = SessionCookies.SplitSessionCookie("wos_session", smallSession, result.Cookies.Select(pair => pair.Key), 16000);
            Assert.Equal(new[] { Pair("wos_session", smallSession) }, small.Cookies);
            Assert.Equal(result.Cookies.Take(result.Cookies.Count - 1).Select(pair => pair.Key), small.StaleNames);

            // A total size that is too small gives the error.
            Assert.ThrowsAny<ArgumentException>(
                () => SessionCookies.SplitSessionCookie("wos_session", sealedSession, Array.Empty<string>(), 8000));
        }

        [Fact]
        public void JoinSessionCookie_ASurrogateWithNoPair_GivesNull()
        {
            var high = ((char)0xD800).ToString();
            var low = ((char)0xDC00).ToString();
            var texts = new[]
            {
                high,
                low,
                low + high,
                "abc" + high,
                high + "abc",
                "abc" + low + "def",
                high + high + low,
                high + low + low,
            };

            foreach (var text in texts)
            {
                // The tags of encoders that do not refuse the text.
                var lenientTags = new[]
                {
                    Tag(Encoding.UTF8.GetBytes(text)),
                    Tag(Encoding.ASCII.GetBytes(text)),
                    Tag(text.SelectMany(GeneralizedUtf8).ToArray()),
                    Tag(Encoding.Unicode.GetBytes(text)),
                };

                foreach (var tag in lenientTags)
                {
                    Assert.Null(Join("s", Pair("s", "chunks-1-" + tag), Pair("s_0", text)));
                    Assert.Null(Join("s", Pair("s", "chunks-2-" + tag), Pair("s_0", text), Pair("s_1", "x")));
                    Assert.Null(Join("s", Pair("s", "chunks-2-" + tag), Pair("s_0", "x"), Pair("s_1", text)));
                }

                // A head value that is not a marker is the result as it is.
                Assert.Equal(text, Join("s", Pair("s", text), Pair("s_0", "x")));

                // A cookie name with the text next to a valid session.
                var tagOfAb = Tag(Encoding.UTF8.GetBytes("ab"));
                Assert.Equal("abc", Join("s", Pair(text, "x"), Pair("s" + text, "x"), Pair("s_" + text, "x"), Pair("s", "abc")));
                Assert.Equal(
                    "ab",
                    Join("s", Pair("s_0" + text, "x"), Pair("s", "chunks-2-" + tagOfAb), Pair("s_0", "a"), Pair(text, "x"), Pair("s_1", "b")));

                // An element of the names with the text.
                var names = new[] { text, "s", "s" + text, "s_" + text, "s_0" + text, text + "s", "s_0" };
                Assert.Equal(new[] { "s", "s_0" }, SessionCookies.SessionCookieNames("s", names));
                var result = SessionCookies.SplitSessionCookie("s", "abc", names, NoTotalLimit, 27);
                Assert.Equal(new[] { Pair("s", "abc") }, result.Cookies);
                Assert.Equal(new[] { "s_0" }, result.StaleNames);

                // The name and the value of the session cannot have the text.
                Assert.ThrowsAny<ArgumentException>(() => SessionCookies.SplitSessionCookie("s" + text, "abc", names, NoTotalLimit));
                Assert.ThrowsAny<ArgumentException>(() => SessionCookies.SplitSessionCookie("s", "abc" + text, names, NoTotalLimit));
                Assert.ThrowsAny<ArgumentException>(() => SessionCookies.JoinSessionCookie(text, Array.Empty<KeyValuePair<string, string>>()));
                Assert.ThrowsAny<ArgumentException>(() => SessionCookies.SessionCookieNames(text, names));
            }
        }

        [Fact]
        public void JoinSessionCookie_ASurrogatePairInTwoChunkCookies_GivesTheValue()
        {
            // U+1F600 has the UTF-16 code units D83D and DE00.
            var high = ((char)0xD83D).ToString();
            var low = ((char)0xDE00).ToString();
            var tag = Tag(new byte[] { 0xF0, 0x9F, 0x98, 0x80 });

            Assert.Equal("f0443a342c5ef547", tag);
            Assert.Equal(high + low, Join("s", Pair("s", "chunks-2-" + tag), Pair("s_0", high), Pair("s_1", low)));
            Assert.Equal(high + low, Join("s", Pair("s", "chunks-1-" + tag), Pair("s_0", high + low)));
            Assert.Null(Join("s", Pair("s", "chunks-2-" + tag), Pair("s_0", low), Pair("s_1", high)));
            Assert.Null(Join("s", Pair("s", "chunks-1-" + tag), Pair("s_0", high)));
        }

        [Fact]
        public void Functions_ANullContainer_ThrowArgumentNullException()
        {
            Assert.Throws<ArgumentNullException>(() => SessionCookies.SplitSessionCookie("s", "abc", null, NoTotalLimit));
            Assert.Throws<ArgumentNullException>(() => SessionCookies.SplitSessionCookie("s", "abc", null, NoTotalLimit, 27));
            Assert.Throws<ArgumentNullException>(() => SessionCookies.SessionCookieNames("s", null));
            Assert.Throws<ArgumentNullException>(() => SessionCookies.JoinSessionCookie("s", null));
            Assert.Throws<ArgumentNullException>(() => SessionCookies.SplitSessionCookie(null, "abc", Array.Empty<string>(), NoTotalLimit));
            Assert.Throws<ArgumentNullException>(() => SessionCookies.SplitSessionCookie("s", null, Array.Empty<string>(), NoTotalLimit));
            Assert.Throws<ArgumentNullException>(() => SessionCookies.SessionCookieNames(null, Array.Empty<string>()));
            Assert.Throws<ArgumentNullException>(() => SessionCookies.JoinSessionCookie(null, Array.Empty<KeyValuePair<string, string>>()));
        }

        [Fact]
        public void Functions_IgnoreANullElementAndANullValue()
        {
            var names = new[] { null, "s_1", null, "s", "other", null, "s_0" };

            Assert.Equal(new[] { "s_1", "s", "s_0" }, SessionCookies.SessionCookieNames("s", names));
            Assert.Equal(new[] { "s_1", "s_0" }, SessionCookies.SplitSessionCookie("s", "abc", names, NoTotalLimit).StaleNames);
            Assert.Empty(SessionCookies.SessionCookieNames("s", new string[] { null, null }));

            var tag = Tag(Encoding.UTF8.GetBytes("ab"));
            Assert.Null(Join("s", Pair("s", null)));
            Assert.Null(Join("s", Pair("s", null), Pair("s_0", "a")));
            Assert.Null(Join("s", Pair("s", "chunks-2-" + tag), Pair("s_0", "a"), Pair("s_1", null)));
            Assert.Equal("ab", Join("s", Pair("s", "chunks-2-" + tag), Pair("s_0", "a"), Pair("s_1", "b"), Pair("s_2", null)));
            Assert.Equal("abc", Join("s", Pair("theme", null), Pair("s", "abc")));
            Assert.Equal("abc", SessionCookies.JoinSessionCookie("s", new Dictionary<string, string> { ["theme"] = null, ["s"] = "abc" }));
        }

        [Fact]
        public void JoinSessionCookie_IgnoresAPairWithANullName()
        {
            var tag = Tag(Encoding.UTF8.GetBytes("ab"));

            Assert.Equal("abc", Join("s", Pair(null, "x"), Pair("s", "abc"), Pair(null, null)));
            Assert.Equal("ab", Join("s", Pair(null, "x"), Pair("s", "chunks-2-" + tag), Pair("s_0", "a"), Pair(null, "y"), Pair("s_1", "b")));
            Assert.Null(Join("s", Pair(null, "abc")));
            Assert.Null(Join("s", default(KeyValuePair<string, string>)));
        }

        [Fact]
        public void JoinSessionCookie_TheFirstPairOfANameCounts_AlsoWithANullValue()
        {
            var tag = Tag(Encoding.UTF8.GetBytes("ab"));

            Assert.Equal("first", Join("s", Pair("s", "first"), Pair("s", "second")));
            Assert.Null(Join("s", Pair("s", null), Pair("s", "abc")));
            Assert.Null(Join("s", Pair("s", string.Empty), Pair("s", "abc")));
            Assert.Null(Join("s", Pair("s", "chunks-2-" + tag), Pair("s_0", "a"), Pair("s_1", null), Pair("s_1", "b")));
            Assert.Equal("ab", Join("s", Pair("s", "chunks-2-" + tag), Pair("s_0", "a"), Pair("s_1", "b"), Pair("s_1", null)));
        }

        [Fact]
        public void Functions_CompareTheNamesExactly_AlsoForADictionaryThatIgnoresTheLetterCase()
        {
            var tag = Tag(Encoding.UTF8.GetBytes("ab"));
            var upperCase = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["S"] = "chunks-2-" + tag,
                ["S_0"] = "a",
                ["S_1"] = "b",
            };
            var mixed = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["s"] = "chunks-2-" + tag,
                ["S_0"] = "a",
                ["s_1"] = "b",
            };

            Assert.Equal("ab", SessionCookies.JoinSessionCookie("S", upperCase));
            Assert.Null(SessionCookies.JoinSessionCookie("s", upperCase));
            Assert.Null(SessionCookies.JoinSessionCookie("s", mixed));
            Assert.Empty(SessionCookies.SessionCookieNames("s", upperCase.Keys));
            Assert.Equal(new[] { "s", "s_1" }, SessionCookies.SessionCookieNames("s", mixed.Keys));
            Assert.Equal(new[] { "s_1" }, SessionCookies.SplitSessionCookie("s", "abc", mixed.Keys, NoTotalLimit).StaleNames);
        }

        [Fact]
        public void SessionCookieNames_LogoutWithTheHeadCookieName_RemovesTheSession_WhenTheRequestHasAnotherLetterCase()
        {
            var samples = Samples.Value.Where(sample => sample.Name.Any(char.IsAsciiLetter)).ToList();
            Assert.True(samples.Count(sample => sample.Result.Cookies.Count == 1) >= 100);
            Assert.True(samples.Count(sample => sample.Result.Cookies.Count > 1) >= 100);

            foreach (var sample in samples)
            {
                // The browser has the cookies of the session.
                var jar = Jar(sample.Result.Cookies);

                // The request also has each name in the other letter case,
                // and those cookies come first. The reader of the request
                // ignores the letter case. It keeps the first name of a
                // cookie with the last value.
                var request = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                foreach (var cookie in sample.Result.Cookies)
                {
                    request[OtherLetterCase(cookie.Key)] = "x";
                }

                foreach (var cookie in sample.Result.Cookies)
                {
                    request[cookie.Key] = cookie.Value;
                }

                Assert.Equal(sample.Result.Cookies.Count, request.Count);
                Assert.DoesNotContain(request.Keys, key => jar.ContainsKey(key));
                var names = SessionCookies.SessionCookieNames(sample.Name, request.Keys);
                Assert.Empty(names);
                Assert.Null(SessionCookies.JoinSessionCookie(sample.Name, request));

                // A logout that deletes only these names deletes no cookie.
                var withTheNamesOnly = Jar(jar);
                Delete(withTheNamesOnly, names);
                Assert.Equal(sample.Value, SessionCookies.JoinSessionCookie(sample.Name, withTheNamesOnly));

                // A logout that also deletes the head cookie by its name
                // removes the session. The chunk cookies stay.
                jar.Remove(sample.Name);
                Delete(jar, names);
                Assert.Null(SessionCookies.JoinSessionCookie(sample.Name, jar));
                Assert.Equal(sample.Result.Cookies.Count - 1, jar.Count);
            }
        }

        [Fact]
        public void JoinSessionCookie_GivesTheSessionAgain_WhenTheChunkCookiesStayAndAHeadCookieComesBack()
        {
            var samples = Samples.Value.Where(sample => sample.Result.Cookies.Count > 1).ToList();
            Assert.True(samples.Count >= 200);

            foreach (var sample in samples)
            {
                // A logout that deletes only the head cookie.
                var jar = Jar(sample.Result.Cookies);
                jar.Remove(sample.Name);
                Assert.Null(SessionCookies.JoinSessionCookie(sample.Name, jar));

                // The chunk cookies that stay give the count and the tag.
                var count = 0;
                var text = new StringBuilder();
                while (jar.TryGetValue(sample.Name + "_" + count.ToString(CultureInfo.InvariantCulture), out var part))
                {
                    text.Append(part);
                    count++;
                }

                Assert.Equal(jar.Count, count);
                jar[sample.Name] = "chunks-" + count.ToString(CultureInfo.InvariantCulture) + "-" + Tag(Encoding.UTF8.GetBytes(text.ToString()));
                Assert.Equal(sample.Value, SessionCookies.JoinSessionCookie(sample.Name, jar));

                // A logout that deletes each cookie of the session leaves
                // no cookie.
                Delete(jar, SessionCookies.SessionCookieNames(sample.Name, jar.Keys.ToList()));
                Assert.Empty(jar);
            }
        }

        [Fact]
        public void SessionCookieNames_WithTheNamesOfTheCookieHeader_GivesEachCookieOfTheSession()
        {
            // A cookie value can have the character `=`. A part can have
            // spaces at its two ends, no `=` or no text.
            var lines = new[]
            {
                "theme=dark; wos_session=chunks-2-0123456789abcdef;wos_session_0=a=b==",
                null,
                " wos_session_1=c ;; flag; =v; WOS_SESSION=x; wos_session_1=d",
                string.Empty,
            };

            var existingNames = NamesOfCookieHeader(lines);

            var expectedNames = new[]
            {
                "theme", "wos_session", "wos_session_0",
                string.Empty,
                "wos_session_1", string.Empty, "flag", string.Empty, "WOS_SESSION", "wos_session_1",
                string.Empty,
            };
            Assert.Equal(expectedNames, existingNames);
            Assert.Equal(
                new[] { "wos_session", "wos_session_0", "wos_session_1" },
                SessionCookies.SessionCookieNames("wos_session", existingNames));
            Assert.Equal(
                new[] { "wos_session_0", "wos_session_1" },
                SessionCookies.SplitSessionCookie("wos_session", "abc", existingNames, NoTotalLimit).StaleNames);
            Assert.Empty(NamesOfCookieHeader(Array.Empty<string>()));
        }

        [Fact]
        public void SplitSessionCookie_WithTheNamesOfTheCookieHeader_KeepsTheTotalSize_WhenTheRequestHasAnotherLetterCase()
        {
            // A session in chunks, and then a session in one cookie. The
            // total size is the size of the first session.
            var first = SessionCookies.SplitSessionCookie("wos_session", new string('a', 9000), Array.Empty<string>(), NoTotalLimit);
            var maxTotalSize = TotalSize(first.Cookies);
            var second = new string('b', 3900);
            Assert.Equal(new[] { "wos_session_0", "wos_session_1", "wos_session_2", "wos_session" }, first.Cookies.Select(pair => pair.Key));

            // The request also has each name in the other letter case, and
            // those cookies come first. The reader of the request ignores
            // the letter case. It keeps the first name of a cookie.
            var sent = first.Cookies
                .Select(cookie => Pair(OtherLetterCase(cookie.Key), "x"))
                .Concat(first.Cookies)
                .ToList();
            var request = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var cookie in sent)
            {
                request[cookie.Key] = cookie.Value;
            }

            // With the names of the reader, the stale chunk cookies stay.
            // All cookies of the session are then larger than the total
            // size.
            var hidden = SessionCookies.SplitSessionCookie("wos_session", second, request.Keys, maxTotalSize);
            Assert.Empty(hidden.StaleNames);
            var withStaleCookies = Jar(first.Cookies);
            Delete(withStaleCookies, hidden.StaleNames);
            Write(withStaleCookies, hidden.Cookies);
            Assert.Equal(4, withStaleCookies.Count);
            Assert.True(TotalSize(withStaleCookies.ToList()) > maxTotalSize);

            // With the names of the header, the function gives the stale
            // names, and the jar has only the cookie of the second session.
            var header = string.Join("; ", sent.Select(cookie => cookie.Key + "=" + cookie.Value));
            var found = SessionCookies.SplitSessionCookie("wos_session", second, NamesOfCookieHeader(new[] { header }), maxTotalSize);
            Assert.Equal(hidden.Cookies, found.Cookies);
            Assert.Equal(new[] { "wos_session_0", "wos_session_1", "wos_session_2" }, found.StaleNames);
            var jar = Jar(first.Cookies);
            Delete(jar, found.StaleNames);
            Write(jar, found.Cookies);
            AssertSameJar(Jar(new[] { Pair("wos_session", second) }), jar);
            Assert.True(TotalSize(jar.ToList()) <= maxTotalSize);
        }

        [Fact]
        public void Functions_WithTheNamesOfTheCookieHeader_FindEachCookieOfTheSession_WhenTheRequestHasAnotherLetterCase()
        {
            var samples = Samples.Value.Where(sample => sample.Name.Any(char.IsAsciiLetter)).ToList();
            Assert.True(samples.Count(sample => sample.Result.Cookies.Count == 1) >= 100);
            Assert.True(samples.Count(sample => sample.Result.Cookies.Count > 1) >= 100);

            foreach (var sample in samples)
            {
                // The browser has the cookies of the session. The request
                // also has each name in the other letter case, and those
                // cookies come first.
                var sent = sample.Result.Cookies
                    .Select(cookie => Pair(OtherLetterCase(cookie.Key), "x"))
                    .Concat(sample.Result.Cookies)
                    .ToList();
                var header = string.Join("; ", sent.Select(cookie => cookie.Key + "=" + cookie.Value));

                // The reader of the request ignores the letter case. It
                // keeps the first name of a cookie with the last value. Thus
                // its names do not have the cookie names of the session.
                var request = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                foreach (var cookie in sent)
                {
                    request[cookie.Key] = cookie.Value;
                }

                Assert.Empty(SessionCookies.SessionCookieNames(sample.Name, request.Keys));

                // The names of the header are the names that the browser
                // sent.
                var existingNames = NamesOfCookieHeader(new[] { header });
                Assert.Equal(sent.Select(cookie => cookie.Key), existingNames);
                var names = SessionCookies.SessionCookieNames(sample.Name, existingNames);
                Assert.Equal(sample.Result.Cookies.Select(cookie => cookie.Key), names);

                // The logout leaves no cookie of the session.
                var afterLogout = Jar(sample.Result.Cookies);
                afterLogout.Remove(sample.Name);
                Delete(afterLogout, names);
                Assert.Empty(afterLogout);

                // The write path of a small session. With the names of the
                // header, the stale names are the chunk cookies. The jar
                // then has only the cookie that the function gives.
                var small = SessionCookies.SplitSessionCookie(sample.Name, "abc", existingNames, NoTotalLimit, sample.MaxCookieSize);
                Assert.Equal(new[] { Pair(sample.Name, "abc") }, small.Cookies);
                Assert.Equal(names.Where(key => key != sample.Name), small.StaleNames);
                var afterWrite = Jar(sample.Result.Cookies);
                Delete(afterWrite, small.StaleNames);
                Write(afterWrite, small.Cookies);
                AssertSameJar(Jar(small.Cookies), afterWrite);

                // With the names of the reader, the function finds no stale
                // name, and the chunk cookies stay.
                var hidden = SessionCookies.SplitSessionCookie(sample.Name, "abc", request.Keys, NoTotalLimit, sample.MaxCookieSize);
                Assert.Equal(small.Cookies, hidden.Cookies);
                Assert.Empty(hidden.StaleNames);
                var withStaleCookies = Jar(sample.Result.Cookies);
                Delete(withStaleCookies, hidden.StaleNames);
                Write(withStaleCookies, hidden.Cookies);
                Assert.Equal(sample.Result.Cookies.Count, withStaleCookies.Count);
            }
        }

        [Theory]
        [InlineData("tr-TR")]
        [InlineData("ar-SA")]
        [InlineData("fa-IR")]
        [InlineData("th-TH")]
        public void Functions_UseNoRulesOfTheCurrentCulture(string cultureName)
        {
            var before = CultureInfo.CurrentCulture;
            try
            {
                CultureInfo.CurrentCulture = new CultureInfo(cultureName);
            }
            catch (CultureNotFoundException)
            {
                // The system does not have the data of this culture.
                return;
            }

            try
            {
                Assert.Equal(cultureName, CultureInfo.CurrentCulture.Name);

                // The names have a small letter i with no dot, a capital
                // letter I with a dot and an Arabic-Indic digit.
                var names = new[] { "sid", "SID_12", "s\u0131d", "S\u0130D", "SID_\u0663", "SID_13", "SID_1\u0663" };
                var value = new string('i', 300);

                var result = SessionCookies.SplitSessionCookie("SID", value, names, NoTotalLimit, 32);

                Assert.Equal(
                    Enumerable.Range(0, 12).Select(index => "SID_" + index.ToString(CultureInfo.InvariantCulture)).Append("SID"),
                    result.Cookies.Select(pair => pair.Key));
                Assert.Equal("chunks-12-" + Tag(Encoding.UTF8.GetBytes(value)), result.Cookies[12].Value);
                Assert.Equal(new[] { "SID_12", "SID_13" }, result.StaleNames);
                Assert.Equal(new[] { "SID_12", "SID_13" }, SessionCookies.SessionCookieNames("SID", names));
                Assert.Equal(value, SessionCookies.JoinSessionCookie("SID", result.Cookies));
                Assert.Null(SessionCookies.JoinSessionCookie("sid", result.Cookies));
                Assert.Equal("CHUNKS-1-" + Tag(Encoding.UTF8.GetBytes("a")), Join("SID", Pair("SID", "CHUNKS-1-" + Tag(Encoding.UTF8.GetBytes("a"))), Pair("SID_0", "a")));
            }
            finally
            {
                CultureInfo.CurrentCulture = before;
            }
        }

        [Fact]
        public void Functions_ReadEachSequenceOneTime_AndDoNotChangeIt()
        {
            var names = new List<string> { "s_3", "other", "s", "s_3", null };
            var namesBefore = names.ToList();
            var value = "abcdefghijklmnopqrstuvwxyz";

            var result = SessionCookies.SplitSessionCookie("s", value, new OneTimeSequence<string>(names), NoTotalLimit, 27);
            var cookies = result.Cookies.ToList();
            var cookiesBefore = cookies.ToList();

            Assert.Equal(new[] { "s_3" }, result.StaleNames);
            Assert.Equal(new[] { "s_3", "s" }, SessionCookies.SessionCookieNames("s", new OneTimeSequence<string>(names)));
            Assert.Equal(
                value,
                SessionCookies.JoinSessionCookie("s", new OneTimeSequence<KeyValuePair<string, string>>(cookies)));
            Assert.Equal(namesBefore, names);
            Assert.Equal(cookiesBefore, cookies);
        }

        [Fact]
        public void SplitSessionCookie_TheLargestAndTheSmallestInt_GiveNoOverflow()
        {
            var value = "abcdefghijklmnopqrstuvwxyz";
            var expected = SessionCookies.SplitSessionCookie("s", value, new[] { "s_2" }, NoTotalLimit, 27);

            var largestTotal = SessionCookies.SplitSessionCookie("s", value, new[] { "s_2" }, int.MaxValue, 27);
            Assert.Equal(expected.Cookies, largestTotal.Cookies);
            Assert.Equal(expected.StaleNames, largestTotal.StaleNames);
            Assert.Equal(3, expected.Cookies.Count);

            var largestSize = SessionCookies.SplitSessionCookie("s", value, new[] { "s_2" }, int.MaxValue, int.MaxValue);
            Assert.Equal(new[] { Pair("s", value) }, largestSize.Cookies);
            Assert.Equal(new[] { "s_2" }, largestSize.StaleNames);

            foreach (var size in new[] { int.MinValue, int.MinValue + 1, -1, 0, 1 })
            {
                Assert.ThrowsAny<ArgumentException>(
                    () => SessionCookies.SplitSessionCookie("s", value, Array.Empty<string>(), NoTotalLimit, size));
                Assert.ThrowsAny<ArgumentException>(
                    () => SessionCookies.SplitSessionCookie("s", value, Array.Empty<string>(), size, 27));
                Assert.ThrowsAny<ArgumentException>(
                    () => SessionCookies.SplitSessionCookie("s", value, Array.Empty<string>(), size, size));
            }
        }

        [Fact]
        public void Functions_ANameAndAnElementOfMoreThan255Bytes_HaveNoLimit()
        {
            var name = new string('n', 300);
            var value = RandomText(new Generator(11), Base64Characters, 9000);
            var staleName = name + "_" + new string('7', 300);

            var result = SessionCookies.SplitSessionCookie(name, value, new[] { staleName, name, name + "x" }, NoTotalLimit);

            Assert.True(result.Cookies.Count > 2);
            Assert.Equal(new[] { staleName }, result.StaleNames);
            Assert.All(result.Cookies, cookie => Assert.True(Size(cookie) <= SessionCookies.DefaultMaxCookieSize));
            Assert.Equal(value, SessionCookies.JoinSessionCookie(name, result.Cookies));
            Assert.Equal(
                new[] { staleName, name },
                SessionCookies.SessionCookieNames(name, new[] { staleName, name + "x", name }));
        }

        [Fact]
        public void SplitSessionCookie_AValueThatNeeds1000Chunks_GivesTheError()
        {
            // The size is 29. The chunks 0 to 9 have 25 bytes, and the chunks
            // 10 to 99 have 24 bytes. The chunks 100 to 998 have 23 bytes.
            var value = new string('a', (10 * 25) + (90 * 24) + (899 * 23));

            var result = SessionCookies.SplitSessionCookie("s", value, Array.Empty<string>(), NoTotalLimit, 29);

            Assert.Equal(1000, result.Cookies.Count);
            Assert.Equal("s_998", result.Cookies[998].Key);
            Assert.StartsWith("chunks-999-", result.Cookies[999].Value);
            Assert.ThrowsAny<ArgumentException>(
                () => SessionCookies.SplitSessionCookie("s", value + "a", Array.Empty<string>(), NoTotalLimit, 29));
        }

        [Fact]
        public void Functions_TheTextOfAnException_HasNoPartOfAnArgument()
        {
            // With these token sizes, the sealed session has the character
            // `=`. That character is not valid in a cookie name.
            var sealedSession = SessionService.SealSessionFromAuthResponse(
                RandomText(new Generator(13), Base64Characters, 300),
                RandomText(new Generator(17), LightCharacters, 30),
                CookiePassword);
            Assert.Contains("=", sealedSession);
            var secretName = RandomText(new Generator(19), LightCharacters, 40);
            var longValue = RandomText(new Generator(23), LightCharacters, 5000);
            var names = new[] { "wos_session", sealedSession, sealedSession + "_0", secretName + "_0" };
            var cookies = new[] { Pair("wos_session", sealedSession), Pair(sealedSession, sealedSession) };
            var exceptions = new List<Exception>();
            Action<Action> record = call => exceptions.Add(Assert.ThrowsAny<ArgumentException>(call));

            // The sealed session is the name. In the first call, the name and
            // the value are in the incorrect sequence.
            record(() => SessionCookies.SplitSessionCookie(sealedSession, "wos_session", names, NoTotalLimit));
            record(() => SessionCookies.JoinSessionCookie(sealedSession, cookies));
            record(() => SessionCookies.SessionCookieNames(sealedSession, names));

            // These calls give each other error of the functions, with secret
            // arguments.
            record(() => SessionCookies.SplitSessionCookie(null, sealedSession, names, NoTotalLimit));
            record(() => SessionCookies.SplitSessionCookie(string.Empty, sealedSession, names, NoTotalLimit));
            record(() => SessionCookies.SplitSessionCookie(secretName, null, names, NoTotalLimit));
            record(() => SessionCookies.SplitSessionCookie(secretName, string.Empty, names, NoTotalLimit));
            record(() => SessionCookies.SplitSessionCookie(secretName, sealedSession + " " + sealedSession, names, NoTotalLimit));
            record(() => SessionCookies.SplitSessionCookie(secretName, "chunks-3-0123456789abcdef", names, NoTotalLimit));
            record(() => SessionCookies.SplitSessionCookie(secretName, sealedSession, null, NoTotalLimit));
            record(() => SessionCookies.SplitSessionCookie(secretName, sealedSession, names, 10));
            record(() => SessionCookies.SplitSessionCookie(secretName, sealedSession, names, NoTotalLimit, 5));
            record(() => SessionCookies.SplitSessionCookie("s", sealedSession, names, NoTotalLimit, 20));
            record(() => SessionCookies.SplitSessionCookie("s", longValue, names, NoTotalLimit, 8));
            record(() => SessionCookies.JoinSessionCookie(secretName, null));
            record(() => SessionCookies.SessionCookieNames(secretName, null));

            Assert.Equal(16, exceptions.Count);
            foreach (var exception in exceptions)
            {
                AssertNoPartOf(exception, sealedSession, secretName, longValue);
            }
        }

        private static IEnumerable<object[]> CaseIds(string function)
        {
            return Cases.Value
                .Where(item => item.Value.GetProperty("fn").GetString() == function)
                .Select(item => new object[] { item.Key });
        }

        private static Dictionary<string, JsonElement> LoadCases()
        {
            var path = Path.Combine(AppContext.BaseDirectory, "testdata", "session_cookies", "cases.json");
            var document = JsonDocument.Parse(File.ReadAllText(path));
            var cases = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
            foreach (var item in document.RootElement.GetProperty("cases").EnumerateArray())
            {
                cases.Add(item.GetProperty("id").GetString(), item);
            }

            return cases;
        }

        // Reads a text of the case file: a JSON string, null, the object
        // {repeat, bytes, offset} or the object {utf16}.
        private static string Text(JsonElement spec)
        {
            if (spec.ValueKind == JsonValueKind.Null)
            {
                return null;
            }

            if (spec.ValueKind == JsonValueKind.String)
            {
                return spec.GetString();
            }

            if (spec.TryGetProperty("utf16", out var units))
            {
                return new string(units.EnumerateArray().Select(unit => (char)unit.GetInt32()).ToArray());
            }

            var repeat = spec.GetProperty("repeat").GetString();
            var offset = spec.TryGetProperty("offset", out var start) ? start.GetInt32() : 0;
            var characters = new char[spec.GetProperty("bytes").GetInt32()];
            for (var index = 0; index < characters.Length; index++)
            {
                characters[index] = repeat[(offset + index) % repeat.Length];
            }

            return new string(characters);
        }

        private static List<string> Names(JsonElement list)
        {
            return list.ValueKind == JsonValueKind.Null ? null : list.EnumerateArray().Select(Text).ToList();
        }

        private static List<KeyValuePair<string, string>> Pairs(JsonElement list)
        {
            return list.EnumerateArray().Select(pair => Pair(Text(pair[0]), Text(pair[1]))).ToList();
        }

        private static List<KeyValuePair<string, string>> Members(JsonElement map)
        {
            return map.EnumerateObject().Select(member => Pair(member.Name, Text(member.Value))).ToList();
        }

        private static SessionCookieSplitResult Split(string name, string value, IEnumerable<string> existingNames, JsonElement sizes)
        {
            var maxTotalSize = sizes.GetProperty("max_total_size").GetInt32();
            return sizes.TryGetProperty("max_cookie_size", out var maxCookieSize)
                ? SessionCookies.SplitSessionCookie(name, value, existingNames, maxTotalSize, maxCookieSize.GetInt32())
                : SessionCookies.SplitSessionCookie(name, value, existingNames, maxTotalSize);
        }

        private static string Join(string name, params KeyValuePair<string, string>[] cookies)
        {
            return SessionCookies.JoinSessionCookie(name, cookies);
        }

        private static KeyValuePair<string, string> Pair(string name, string value)
        {
            return new KeyValuePair<string, string>(name, value);
        }

        private static Dictionary<string, string> Jar(IEnumerable<KeyValuePair<string, string>> cookies)
        {
            var jar = new Dictionary<string, string>(StringComparer.Ordinal);
            Write(jar, cookies);
            return jar;
        }

        private static void Write(Dictionary<string, string> jar, IEnumerable<KeyValuePair<string, string>> cookies)
        {
            foreach (var cookie in cookies)
            {
                jar[cookie.Key] = cookie.Value;
            }
        }

        private static void Delete(Dictionary<string, string> jar, IEnumerable<string> names)
        {
            foreach (var name in names)
            {
                jar.Remove(name);
            }
        }

        private static Dictionary<string, string> OtherCookies(string name, Dictionary<string, string> jar)
        {
            return Jar(jar.Where(pair => !IsSessionCookieName(name, pair.Key)));
        }

        // Changes each ASCII letter to the other letter case.
        private static string OtherLetterCase(string text)
        {
            return new string(text
                .Select(character => char.IsAsciiLetterLower(character) ? char.ToUpperInvariant(character) : char.ToLowerInvariant(character))
                .ToArray());
        }

        // The code of the doc examples that takes the cookie names from the
        // lines of the `Cookie` request header.
        private static List<string> NamesOfCookieHeader(IEnumerable<string> lines)
        {
            return lines
                .SelectMany(line => (line ?? string.Empty).Split(';'))
                .Select(pair => pair.Split('=')[0].Trim())
                .ToList();
        }

        private static void AssertSameJar(Dictionary<string, string> expected, Dictionary<string, string> actual)
        {
            Assert.Equal(
                expected.OrderBy(pair => pair.Key, StringComparer.Ordinal),
                actual.OrderBy(pair => pair.Key, StringComparer.Ordinal));
        }

        // Makes sure that the message and the text form of the exception
        // have no part of 8 characters of a secret text.
        private static void AssertNoPartOf(Exception exception, params string[] secrets)
        {
            var text = exception.Message + "\n" + exception.ToString();
            foreach (var secret in secrets)
            {
                for (var start = 0; start + 8 <= secret.Length; start++)
                {
                    Assert.DoesNotContain(secret.Substring(start, 8), text, StringComparison.Ordinal);
                }
            }
        }

        // The functions below are a second implementation of the rules. The
        // tests compare the results of the SDK with them.
        private static bool IsSessionCookieName(string name, string candidate)
        {
            if (candidate == name)
            {
                return true;
            }

            var digits = candidate.StartsWith(name + "_", StringComparison.Ordinal)
                ? candidate.Substring(name.Length + 1)
                : string.Empty;
            return digits.Length > 0 && digits.All(digit => "0123456789".Contains(digit));
        }

        private static int Weight(string text)
        {
            return text.Sum(character => LightCharacters.Contains(character) ? 1 : 3);
        }

        private static int Size(KeyValuePair<string, string> cookie)
        {
            return Weight(cookie.Key) + 1 + Weight(cookie.Value);
        }

        private static int TotalSize(IReadOnlyList<KeyValuePair<string, string>> cookies)
        {
            return cookies.Sum(Size) + (2 * (cookies.Count - 1));
        }

        // The size of a cookie after a framework percent-encodes it.
        private static int EncodedSize(KeyValuePair<string, string> cookie)
        {
            return Uri.EscapeDataString(cookie.Key).Length + 1 + Uri.EscapeDataString(cookie.Value).Length;
        }

        private static string Tag(byte[] bytes)
        {
            return Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant().Substring(0, 16);
        }

        // The bytes of one UTF-16 code unit in the form of UTF-8, also for a
        // surrogate. A strict UTF-8 encoder refuses a surrogate.
        private static byte[] GeneralizedUtf8(char unit)
        {
            if (unit < 0x80)
            {
                return new[] { (byte)unit };
            }

            if (unit < 0x800)
            {
                return new[] { (byte)(0xC0 | (unit >> 6)), (byte)(0x80 | (unit & 0x3F)) };
            }

            return new[]
            {
                (byte)(0xE0 | (unit >> 12)),
                (byte)(0x80 | ((unit >> 6) & 0x3F)),
                (byte)(0x80 | (unit & 0x3F)),
            };
        }

        private static string ChangeOneCharacter(string value, int position)
        {
            // The new character has the same size as the old character.
            var old = value[position];
            var candidates = LightCharacters.Contains(old) ? "ab" : "+/";
            var replacement = old == candidates[0] ? candidates[1] : candidates[0];
            return value.Substring(0, position) + replacement + value.Substring(position + 1);
        }

        private static string RandomText(Generator generator, string alphabet, int length)
        {
            var characters = new char[length];
            for (var index = 0; index < length; index++)
            {
                characters[index] = alphabet[generator.Next(alphabet.Length)];
            }

            return new string(characters);
        }

        // Each printable ASCII character that RFC 6265 permits in a cookie
        // value.
        private static string CookieValueCharacters()
        {
            return new string(Enumerable.Range(0x21, 0x7E - 0x21 + 1)
                .Select(code => (char)code)
                .Where(character => !"\",;\\".Contains(character))
                .ToArray());
        }

        // Makes the same inputs each time, from a generator with a fixed
        // seed. Each input gives a result.
        private static List<Sample> MakeSamples()
        {
            var generator = new Generator(20261204);
            var alphabets = new[] { LightCharacters, Base64Characters, CookieValueCharacters(), "+/=" };
            var samples = new List<Sample>();
            for (var round = 0; round < SampleCount; round++)
            {
                var name = round % 7 == 0 ? "wos_session" : RandomText(generator, NameCharacters, 1 + generator.Next(12));
                var value = RandomText(generator, alphabets[generator.Next(alphabets.Length)], 1 + generator.Next(400));
                if (value.StartsWith("chunks-", StringComparison.Ordinal))
                {
                    value = "x" + value;
                }

                // The smallest size has space for the head cookie with a
                // marker. One round in three gives small chunks, and one
                // round in three gives a size that is not smaller than the
                // value.
                var additions = new[]
                {
                    generator.Next(40),
                    Weight(value) + generator.Next(40),
                    generator.Next(Weight(value) + 12),
                };
                var maxCookieSize = Weight(name) + 28 + additions[round % 3];
                var startJar = MakeStartJar(generator, name);
                var sample = new Sample
                {
                    Name = name,
                    Value = value,
                    MaxCookieSize = maxCookieSize,
                    StartJar = startJar,
                    Result = SessionCookies.SplitSessionCookie(
                        name,
                        value,
                        startJar.Select(pair => pair.Key).ToList(),
                        NoTotalLimit,
                        maxCookieSize),
                };
                samples.Add(sample);
            }

            return samples;
        }

        // Makes the cookies of a request. The jar can have the cookies of an
        // earlier session and a marker of a different session. It can have
        // chunk cookies with no head cookie, names with zeros at the start
        // and other names. The jar has one cookie for each name.
        private static List<KeyValuePair<string, string>> MakeStartJar(Generator generator, string name)
        {
            var jar = new List<KeyValuePair<string, string>>();
            if (generator.Next(10) == 0)
            {
                return jar;
            }

            Action<string, string> add = (cookieName, value) =>
            {
                if (jar.All(pair => pair.Key != cookieName))
                {
                    jar.Insert(generator.Next(jar.Count + 1), Pair(cookieName, value));
                }
            };

            if (generator.Next(4) != 0)
            {
                var earlier = RandomText(generator, Base64Characters, 1 + generator.Next(500));
                var earlierSize = Weight(name) + 28 + generator.Next(Weight(earlier) + 12);
                foreach (var cookie in SessionCookies.SplitSessionCookie(name, earlier, Array.Empty<string>(), NoTotalLimit, earlierSize).Cookies)
                {
                    add(cookie.Key, cookie.Value);
                }
            }

            if (generator.Next(3) == 0)
            {
                add(name, "chunks-" + (1 + generator.Next(999)) + "-" + Tag(BitConverter.GetBytes(generator.Next(1000))));
            }

            if (generator.Next(3) == 0)
            {
                add(name, RandomText(generator, Base64Characters, 1 + generator.Next(40)));
            }

            for (var count = generator.Next(6); count > 0; count--)
            {
                add(name + "_" + generator.Next(1200), RandomText(generator, Base64Characters, 1 + generator.Next(30)));
            }

            foreach (var suffix in new[] { "_00", "_01", "_007", "_0000000000000000000000005" })
            {
                if (generator.Next(3) == 0)
                {
                    add(name + suffix, "zeros");
                }
            }

            foreach (var other in new[] { "theme", name + "X", name + "_", name + "_x", name + "_1_2", name + "_-1", name + ".0", "x" + name, name + "_1x" })
            {
                if (generator.Next(2) == 0)
                {
                    add(other, RandomText(generator, LightCharacters, 1 + generator.Next(10)));
                }
            }

            return jar;
        }

        private sealed class Sample
        {
            public string Name { get; set; }

            public string Value { get; set; }

            public int MaxCookieSize { get; set; }

            public List<KeyValuePair<string, string>> StartJar { get; set; }

            public SessionCookieSplitResult Result { get; set; }
        }

        // A generator of numbers that gives the same sequence for the same
        // seed on each platform (SplitMix64).
        private sealed class Generator
        {
            private ulong state;

            public Generator(ulong seed)
            {
                this.state = seed;
            }

            public int Next(int exclusiveLimit)
            {
                unchecked
                {
                    this.state += 0x9E3779B97F4A7C15UL;
                    var mixed = this.state;
                    mixed = (mixed ^ (mixed >> 30)) * 0xBF58476D1CE4E5B9UL;
                    mixed = (mixed ^ (mixed >> 27)) * 0x94D049BB133111EBUL;
                    mixed ^= mixed >> 31;
                    return (int)(mixed % (ulong)exclusiveLimit);
                }
            }
        }

        // A sequence that the function can read one time only. A second
        // read throws an exception.
        private sealed class OneTimeSequence<T> : IEnumerable<T>
        {
            private readonly IEnumerable<T> items;
            private bool isRead;

            public OneTimeSequence(IEnumerable<T> items)
            {
                this.items = items;
            }

            public IEnumerator<T> GetEnumerator()
            {
                if (this.isRead)
                {
                    throw new InvalidOperationException("The function read the sequence two times.");
                }

                this.isRead = true;
                return this.items.GetEnumerator();
            }

            IEnumerator IEnumerable.GetEnumerator()
            {
                return this.GetEnumerator();
            }
        }
    }
}
