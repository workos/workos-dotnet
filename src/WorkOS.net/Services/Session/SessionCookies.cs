// @oagen-ignore-file
namespace WorkOS
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Security.Cryptography;
    using System.Text;

    /// <summary>
    /// Functions that keep one sealed session in more than one cookie.
    /// </summary>
    /// <remarks>
    /// <para>
    /// A browser does not store a cookie that is larger than 4096 bytes, and
    /// it gives no error. A sealed session with a large access token can be
    /// larger, for example a token with many claims. The application then
    /// calls these functions to keep one sealed session in more than one
    /// cookie.
    /// </para>
    /// <para>
    /// The functions do no I/O and need no client. The application reads and
    /// writes the cookies. The functions do not seal, unseal or verify a
    /// session. Use the functions of <see cref="SessionService"/> for that.
    /// </para>
    /// <para>
    /// The head cookie has the name that the application gives. If the
    /// session fits in one cookie, the head cookie has the sealed value. That
    /// cookie is the same as the cookie that an application writes without
    /// these functions.
    /// </para>
    /// <para>
    /// If the session does not fit, the head cookie has the marker
    /// <c>chunks-N-T</c>. <c>N</c> is the count of chunks. <c>T</c> is the
    /// first 16 hexadecimal characters of the SHA-256 digest of the sealed
    /// value. The chunk cookies have the names <c>name_0</c> to
    /// <c>name_{N-1}</c>. Their values in that sequence make the sealed
    /// value.
    /// </para>
    /// <para>
    /// The functions do not make the data smaller. The browser sends all
    /// cookies of the session in one <c>Cookie</c> request header. The server
    /// sends them in <c>Set-Cookie</c> response headers.
    /// </para>
    /// <para>
    /// A server or a proxy has limits for the size of these headers. A
    /// request above the limit fails before the application runs. The
    /// application then cannot delete the cookies. Thus the application must
    /// give <c>maxTotalSize</c>.
    /// </para>
    /// <para>
    /// To find <c>maxTotalSize</c>, use the smaller of these two numbers.
    /// </para>
    /// <list type="bullet">
    /// <item><description>
    /// For the request limit, take the limit of the server and of each proxy
    /// for the <c>Cookie</c> request header. If a limit is for all request
    /// headers together, subtract the size of the other request headers.
    /// Subtract the size of the other cookies. If a limit counts the full
    /// header line, also subtract 10 bytes. These bytes are the text
    /// <c>Cookie: </c> and the line end. Subtract 2 bytes for the separator
    /// between the cookies of the session and the other cookies.
    /// </description></item>
    /// <item><description>
    /// For the response limit, take the limit of the server and of each proxy
    /// for the response headers. Subtract the size of the other response
    /// headers. Subtract 174 bytes for each cookie of the session. These
    /// bytes are the text <c>Set-Cookie: </c>, the line end and 160 bytes of
    /// attributes. Each stale cookie that the application deletes adds one
    /// more <c>Set-Cookie</c> line. The cookie names of the request control
    /// the count of stale cookies.
    /// </description></item>
    /// </list>
    /// <para>
    /// Take each limit from the configuration of the server, and not from a
    /// test request. Find the name of the setting and its default in the
    /// documentation of the server version. For example, Kestrel of ASP.NET
    /// Core 8.0 and 10.0 has the setting
    /// <c>KestrelServerLimits.MaxRequestHeadersTotalSize</c>. Its default is
    /// 32,768 bytes for all request headers together.
    /// </para>
    /// <para>
    /// The size that the functions calculate is an upper limit. They count 3
    /// bytes for each character that a framework can percent-encode. Thus the
    /// size can be larger than the bytes that the browser sends. Do not
    /// increase <c>maxTotalSize</c> to compensate.
    /// </para>
    /// <para>
    /// Delete each cookie of
    /// <see cref="SessionCookieSplitResult.StaleNames"/> in the same response
    /// that writes the cookies. The size check counts only the cookies that
    /// <see cref="SplitSessionCookie"/> gives. The deletion has two reasons.
    /// </para>
    /// <para>
    /// The first reason is the size. If stale chunk cookies stay, the next
    /// <c>Cookie</c> header can be larger than the limit of the server. That
    /// request fails before the application runs.
    /// </para>
    /// <para>
    /// The second reason is an earlier session. Stale chunk cookies can be a
    /// full copy of the earlier sealed session. If the browser later has a
    /// head cookie with the marker of that session,
    /// <see cref="JoinSessionCookie"/> gives the earlier session.
    /// </para>
    /// <para>
    /// When <see cref="SplitSessionCookie"/> throws, write no session cookie.
    /// The browser then keeps the cookies of the earlier session.
    /// <see cref="JoinSessionCookie"/> gives that earlier value on the next
    /// request.
    /// </para>
    /// <para>
    /// After a new sign-in, delete the cookies of the session, as the logout
    /// example of <see cref="SessionCookieNames"/> shows. The earlier session
    /// can be the session of a different user. In other cases, the
    /// application must make a decision. It can delete the cookies of the
    /// session, and the user then signs in again. Or it can keep the earlier
    /// session.
    /// </para>
    /// <para>
    /// The functions set no cookie attributes. Write each cookie of the
    /// session with the same attributes. The attributes of one cookie must
    /// fit in 160 bytes. If they are larger, decrease <c>maxCookieSize</c> by
    /// the difference.
    /// </para>
    /// <para>
    /// Delete a stale cookie with the same Path and Domain. A cookie whose
    /// name starts with <c>__Host-</c> or <c>__Secure-</c> also needs the
    /// Secure attribute in the deletion. Without it, the browser ignores the
    /// deletion. In ASP.NET Core 8.0, <c>Response.Cookies.Delete</c> also
    /// writes the <c>MaxAge</c> of its options. Give it options that have no
    /// <c>MaxAge</c>.
    /// </para>
    /// <para>
    /// Write and read the cookies with the same encoding.
    /// <see cref="JoinSessionCookie"/> needs the decoded values. In ASP.NET
    /// Core 8.0 and 10.0, <c>Response.Cookies.Append</c> encodes the value
    /// and <c>Request.Cookies</c> gives the decoded value.
    /// </para>
    /// <para>
    /// Do not use the names <c>name_0</c>, <c>name_1</c> and so on for other
    /// cookies. Two responses to requests that the browser sent at the same
    /// time can leave cookies of two sessions. If the chunk cookies then do
    /// not agree with the tag of the head cookie,
    /// <see cref="JoinSessionCookie"/> gives <see langword="null"/>. The
    /// user must then sign in again. The application never gets a mix of
    /// two sessions.
    /// </para>
    /// <para>
    /// The browser can have two full sets of session cookies with different
    /// Path or Domain attributes. The browser can then send two cookies with
    /// the same name, and the framework selects one of them. The framework
    /// does the same for one session cookie without these functions.
    /// <c>Request.Cookies</c> of ASP.NET Core 8.0 and 10.0 keeps one cookie
    /// of a name, with the last value. It ignores the letter case of the
    /// name.
    /// </para>
    /// <para>
    /// Thus <c>Request.Cookies.Keys</c> is not the list of the names that
    /// the browser sent. A request can have a second cookie whose name is
    /// different only in letter case. <c>Request.Cookies.Keys</c> then has
    /// only one of the two names. If it has the name of the second cookie,
    /// the functions do not find the cookie of the session, because they
    /// compare the names exactly. <see cref="SessionCookieNames"/> and
    /// <see cref="SessionCookieSplitResult.StaleNames"/> then do not have
    /// its name.
    /// </para>
    /// <para>
    /// Do not give <c>Request.Cookies.Keys</c> as <c>existingNames</c>. Take
    /// the names from the text of the <c>Cookie</c> request header. The
    /// parts of that text have <c>;</c> between them. The name of a cookie
    /// is the text before the first <c>=</c> of a part, without the spaces
    /// at its ends. The examples of <see cref="SplitSessionCookie"/> and
    /// <see cref="SessionCookieNames"/> show the code.
    /// </para>
    /// <para>
    /// A cookie of the session that the functions do not find stays in the
    /// browser. Stale chunk cookies that stay can make all cookies of the
    /// session larger than <c>maxTotalSize</c>. Chunk cookies that stay
    /// after a logout contain the full sealed session. A person who can read
    /// them can calculate the tag and add a head cookie with the marker.
    /// <see cref="JoinSessionCookie"/> then gives the session of before the
    /// logout.
    /// </para>
    /// <para>
    /// Thus a logout must delete each cookie of the session. Always delete
    /// the head cookie by its name. Then delete each cookie that
    /// <see cref="SessionCookieNames"/> gives for the names of the
    /// <c>Cookie</c> header. With no head cookie,
    /// <see cref="JoinSessionCookie"/> gives <see langword="null"/>.
    /// </para>
    /// <para>
    /// Use this deploy sequence for an application with more than one
    /// instance.
    /// </para>
    /// <list type="number">
    /// <item><description>
    /// First deploy a version that reads the session with
    /// <see cref="JoinSessionCookie"/> and still writes one cookie only. When
    /// this version writes or deletes the session cookie, it also deletes
    /// each other cookie that <see cref="SessionCookieNames"/> gives. The
    /// logout deletes them too.
    /// </description></item>
    /// <item><description>
    /// When each instance runs that version, deploy the version that writes
    /// with <see cref="SplitSessionCookie"/>.
    /// </description></item>
    /// </list>
    /// <para>
    /// The version of step 1 also reads the one cookie that an older version
    /// wrote. An instance of an older version cannot read a session in
    /// chunks. It reads the marker as the sealed value, and the unseal
    /// function fails.
    /// </para>
    /// <para>
    /// A rollback has a hazard. A version without these functions writes the
    /// head cookie and does not delete the chunk cookies. The <c>Cookie</c>
    /// header can then be larger than the limit of the server. Roll back only
    /// to the version of step 1.
    /// </para>
    /// </remarks>
    public static class SessionCookies
    {
        /// <summary>
        /// The default of the parameter <c>maxCookieSize</c> of
        /// <see cref="SplitSessionCookie"/>, in bytes. It is 4096 minus 160
        /// bytes for the cookie attributes.
        /// </summary>
        public const int DefaultMaxCookieSize = 3936;

        private const int MaxChunks = 999;
        private const int TagLength = 16;
        private const char Separator = '_';
        private const string MarkerPrefix = "chunks-";
        private const string NamePunctuation = "!#&'*+-.^_`|~";

        /// <summary>
        /// Gives the cookies to write for a sealed session, and the names of
        /// the stale cookies to delete.
        /// </summary>
        /// <remarks>
        /// <para>
        /// The size of a cookie is the size of the name, plus 1 for the
        /// <c>=</c>, plus the size of the value. An ASCII letter, an ASCII
        /// digit, <c>-</c>, <c>_</c> and <c>.</c> count as 1 byte. Each other
        /// character counts as 3 bytes, because a framework can
        /// percent-encode it.
        /// </para>
        /// <para>
        /// If the size of the head cookie with the sealed value is not larger
        /// than <paramref name="maxCookieSize"/>, the result has that one
        /// cookie. If not, the result has the chunk cookies and then the head
        /// cookie with the marker. The total size is the sum of the sizes of
        /// the cookies, plus 2 for each cookie after the first one.
        /// </para>
        /// <para>
        /// The function does no I/O. Refer to <see cref="SessionCookies"/>
        /// for the limits of the server, the deploy sequence and the
        /// rollback.
        /// </para>
        /// </remarks>
        /// <example>
        /// The write path in ASP.NET Core. Take the cookie names from the
        /// <c>Cookie</c> request header, and not from
        /// <c>Request.Cookies.Keys</c>:
        /// <code>
        /// var sealedSession = SessionService.SealSessionFromAuthResponse(
        ///     accessToken,
        ///     refreshToken,
        ///     cookiePassword);
        /// var options = new CookieOptions
        /// {
        ///     Path = "/",
        ///     HttpOnly = true,
        ///     Secure = true,
        ///     SameSite = SameSiteMode.Lax,
        /// };
        /// var existingNames = Request.Headers.Cookie
        ///     .SelectMany(line => (line ?? string.Empty).Split(';'))
        ///     .Select(pair => pair.Split('=')[0].Trim())
        ///     .ToList();
        /// try
        /// {
        ///     var split = SessionCookies.SplitSessionCookie(
        ///         "wos_session",
        ///         sealedSession,
        ///         existingNames,
        ///         maxTotalSize);
        ///     foreach (var staleName in split.StaleNames)
        ///     {
        ///         Response.Cookies.Delete(staleName, options);
        ///     }
        ///
        ///     foreach (var cookie in split.Cookies)
        ///     {
        ///         Response.Cookies.Append(cookie.Key, cookie.Value, options);
        ///     }
        /// }
        /// catch (ArgumentException)
        /// {
        ///     // The session is too large. Write no session cookie.
        ///     // After a new sign-in, delete the cookies of the session here.
        /// }
        /// </code>
        /// </example>
        /// <param name="name">
        /// The cookie name of the session. It must not be empty. Each
        /// character must be an ASCII letter, an ASCII digit or one of
        /// <c>! # &amp; ' * + - . ^ _ ` | ~</c>.
        /// </param>
        /// <param name="value">
        /// The sealed session, for example the result of
        /// <see cref="SessionService.SealSessionFromAuthResponse"/>. It must
        /// not be empty, and it must not be a marker. Each character must be
        /// a cookie-value character of RFC 6265.
        /// </param>
        /// <param name="existingNames">
        /// The exact cookie names of the current request. In ASP.NET Core,
        /// take them from the <c>Cookie</c> request header, and not from
        /// <c>Request.Cookies.Keys</c>. The function ignores a
        /// <see langword="null"/> element.
        /// </param>
        /// <param name="maxTotalSize">
        /// The largest size in bytes that all cookies of the session can have
        /// together. It has no default, because the SDK does not know the
        /// limits of the server.
        /// </param>
        /// <param name="maxCookieSize">
        /// The largest size in bytes of one cookie. The default is
        /// <see cref="DefaultMaxCookieSize"/>. The function uses a value
        /// above 4096 as it is, but a browser does not store a cookie of that
        /// size.
        /// </param>
        /// <returns>The cookies to write and the names of the cookies to delete.</returns>
        /// <exception cref="ArgumentNullException">
        /// <paramref name="name"/>, <paramref name="value"/> or
        /// <paramref name="existingNames"/> is <see langword="null"/>.
        /// </exception>
        /// <exception cref="ArgumentException">
        /// <paramref name="name"/> or <paramref name="value"/> is not valid.
        /// Or <paramref name="maxCookieSize"/> is too small for one chunk or
        /// for the head cookie. Or the value needs more than 999 chunks. Or
        /// all cookies together are larger than
        /// <paramref name="maxTotalSize"/>.
        /// </exception>
        public static SessionCookieSplitResult SplitSessionCookie(
            string name,
            string value,
            IEnumerable<string> existingNames,
            int maxTotalSize,
            int maxCookieSize = DefaultMaxCookieSize)
        {
            CheckName(name);
            CheckValue(value);
            if (existingNames == null)
            {
                throw new ArgumentNullException(nameof(existingNames));
            }

            var cookies = new List<KeyValuePair<string, string>>();
            var headSize = Weight(name) + 1;
            if (headSize + Weight(value) <= maxCookieSize)
            {
                cookies.Add(new KeyValuePair<string, string>(name, value));
            }
            else
            {
                var position = 0;
                while (position < value.Length)
                {
                    var index = cookies.Count;
                    if (index >= MaxChunks)
                    {
                        throw new ArgumentException("The value needs more than 999 chunks.", nameof(maxCookieSize));
                    }

                    var chunkName = ChunkName(name, index);
                    var capacity = maxCookieSize - Weight(chunkName) - 1;
                    var used = 0L;
                    var end = position;
                    while (end < value.Length && used + WeightOf(value[end]) <= capacity)
                    {
                        used += WeightOf(value[end]);
                        end++;
                    }

                    if (end == position)
                    {
                        throw new ArgumentException("The size is too small for one chunk.", nameof(maxCookieSize));
                    }

                    cookies.Add(new KeyValuePair<string, string>(chunkName, value.Substring(position, end - position)));
                    position = end;
                }

                var marker = MarkerPrefix + cookies.Count.ToString(CultureInfo.InvariantCulture) + "-" + TagOf(value);
                if (headSize + Weight(marker) > maxCookieSize)
                {
                    throw new ArgumentException("The size is too small for the head cookie.", nameof(maxCookieSize));
                }

                cookies.Add(new KeyValuePair<string, string>(name, marker));
            }

            // The `; ` between two cookies in a `Cookie` header has 2 bytes.
            var totalSize = 2L * (cookies.Count - 1);
            var written = new HashSet<string>(StringComparer.Ordinal);
            foreach (var cookie in cookies)
            {
                totalSize += Weight(cookie.Key) + 1 + Weight(cookie.Value);
                written.Add(cookie.Key);
            }

            if (totalSize > maxTotalSize)
            {
                throw new ArgumentException("The cookies of the session are larger than the total size.", nameof(maxTotalSize));
            }

            return new SessionCookieSplitResult(
                cookies.AsReadOnly(),
                FindSessionCookieNames(name, existingNames, written).AsReadOnly());
        }

        /// <summary>
        /// Gives the sealed session from the cookies of a request.
        /// </summary>
        /// <remarks>
        /// <para>
        /// The function reads the head cookie. If its value is not a marker,
        /// that value is the result. If its value is a marker, the function
        /// reads exactly the chunk cookies that the marker names, and the
        /// result is their concatenation.
        /// </para>
        /// <para>
        /// The result is <see langword="null"/> in each of these conditions.
        /// </para>
        /// <list type="bullet">
        /// <item><description>
        /// The head cookie is absent or empty.
        /// </description></item>
        /// <item><description>
        /// A chunk cookie that the marker names is absent or empty.
        /// </description></item>
        /// <item><description>
        /// The concatenation has a surrogate with no pair.
        /// </description></item>
        /// <item><description>
        /// The tag of the concatenation is not equal to the tag in the
        /// marker.
        /// </description></item>
        /// </list>
        /// <para>
        /// The function throws no exception for the content of
        /// <paramref name="cookies"/>. It compares each cookie name exactly,
        /// with no change of letter case. If a name occurs more than one time
        /// in the sequence, the first one counts. The function ignores a pair
        /// with a <see langword="null"/> name. A <see langword="null"/> value
        /// is the same as an absent cookie.
        /// </para>
        /// <para>
        /// The function does not check that the result is a valid sealed
        /// session. The unseal function does that. The tag is not a
        /// signature. It only binds the chunk cookies to the head cookie.
        /// </para>
        /// </remarks>
        /// <example>
        /// The read path in ASP.NET Core:
        /// <code>
        /// var sealedSession = SessionCookies.JoinSessionCookie("wos_session", Request.Cookies);
        /// if (sealedSession != null)
        /// {
        ///     var result = await client.Session.AuthenticateAsync(sealedSession, cookiePassword);
        /// }
        /// </code>
        /// </example>
        /// <param name="name">
        /// The cookie name of the session. The rules are the same as for
        /// <see cref="SplitSessionCookie"/>.
        /// </param>
        /// <param name="cookies">
        /// The cookies of the current request with decoded values, for
        /// example <c>Request.Cookies</c> or a dictionary.
        /// </param>
        /// <returns>
        /// The sealed session, or <see langword="null"/> if the cookies do
        /// not have one full session.
        /// </returns>
        /// <exception cref="ArgumentNullException">
        /// <paramref name="name"/> or <paramref name="cookies"/> is
        /// <see langword="null"/>.
        /// </exception>
        /// <exception cref="ArgumentException">
        /// <paramref name="name"/> is not valid.
        /// </exception>
        public static string? JoinSessionCookie(
            string name,
            IEnumerable<KeyValuePair<string, string>> cookies)
        {
            CheckName(name);
            if (cookies == null)
            {
                throw new ArgumentNullException(nameof(cookies));
            }

            // The function reads the sequence one time. It keeps the first
            // value of each cookie name of the session.
            var found = new Dictionary<string, string?>(StringComparer.Ordinal);
            foreach (var cookie in cookies)
            {
                if (cookie.Key != null && IsSessionCookieName(name, cookie.Key))
                {
                    found.TryAdd(cookie.Key, cookie.Value);
                }
            }

            if (!found.TryGetValue(name, out var head) || string.IsNullOrEmpty(head))
            {
                return null;
            }

            if (!TryReadMarker(head, out var count, out var tag))
            {
                return head;
            }

            var parts = new string[count];
            for (var index = 0; index < count; index++)
            {
                if (!found.TryGetValue(ChunkName(name, index), out var part) || string.IsNullOrEmpty(part))
                {
                    return null;
                }

                parts[index] = part;
            }

            var joined = string.Concat(parts);
            if (!HasUtf8Form(joined))
            {
                return null;
            }

            // The time of this comparison does not depend on the position of
            // the first character that is different.
            var isSameTag = CryptographicOperations.FixedTimeEquals(
                Encoding.ASCII.GetBytes(TagOf(joined)),
                Encoding.ASCII.GetBytes(tag));
            return isSameTag ? joined : null;
        }

        /// <summary>
        /// Gives the names of all cookies of the session in a request, for a
        /// logout.
        /// </summary>
        /// <remarks>
        /// <para>
        /// A cookie name of the session is <paramref name="name"/>, or
        /// <paramref name="name"/> plus <c>_</c> plus one or more ASCII
        /// digits. The result has each such element of
        /// <paramref name="existingNames"/> one time, in the sequence of the
        /// first occurrence. The function compares the names exactly, with no
        /// change of letter case.
        /// </para>
        /// <para>
        /// The result has only names that <paramref name="existingNames"/>
        /// has. Thus a logout deletes each cookie of the session only if the
        /// request has all of them. Make sure that the browser sends the
        /// cookies of the session with the logout request. For example, the
        /// Path attribute of the cookies must include the logout URL.
        /// </para>
        /// <para>
        /// With <c>Request.Cookies.Keys</c>, the result can be empty when the
        /// browser has cookies of the session. Chunk cookies that stay after
        /// a logout contain the full sealed session. Refer to
        /// <see cref="SessionCookies"/> for the cause and for the hazard.
        /// </para>
        /// </remarks>
        /// <example>
        /// The logout in ASP.NET Core. Use the cookie options of the write
        /// path. Take the cookie names from the <c>Cookie</c> request header,
        /// and not from <c>Request.Cookies.Keys</c>. Always delete the head
        /// cookie by its name:
        /// <code>
        /// var existingNames = Request.Headers.Cookie
        ///     .SelectMany(line => (line ?? string.Empty).Split(';'))
        ///     .Select(pair => pair.Split('=')[0].Trim())
        ///     .ToList();
        /// Response.Cookies.Delete("wos_session", options);
        /// foreach (var cookieName in SessionCookies.SessionCookieNames("wos_session", existingNames))
        /// {
        ///     Response.Cookies.Delete(cookieName, options);
        /// }
        /// </code>
        /// </example>
        /// <param name="name">
        /// The cookie name of the session. The rules are the same as for
        /// <see cref="SplitSessionCookie"/>.
        /// </param>
        /// <param name="existingNames">
        /// The exact cookie names of the current request. In ASP.NET Core,
        /// take them from the <c>Cookie</c> request header, and not from
        /// <c>Request.Cookies.Keys</c>. The function ignores a
        /// <see langword="null"/> element.
        /// </param>
        /// <returns>The cookie names of the session in the request.</returns>
        /// <exception cref="ArgumentNullException">
        /// <paramref name="name"/> or <paramref name="existingNames"/> is
        /// <see langword="null"/>.
        /// </exception>
        /// <exception cref="ArgumentException">
        /// <paramref name="name"/> is not valid.
        /// </exception>
        public static IReadOnlyList<string> SessionCookieNames(
            string name,
            IEnumerable<string> existingNames)
        {
            CheckName(name);
            if (existingNames == null)
            {
                throw new ArgumentNullException(nameof(existingNames));
            }

            return FindSessionCookieNames(name, existingNames, null).AsReadOnly();
        }

        private static void CheckName(string name)
        {
            if (name == null)
            {
                throw new ArgumentNullException(nameof(name));
            }

            if (name.Length == 0)
            {
                throw new ArgumentException("The cookie name is empty.", nameof(name));
            }

            foreach (var character in name)
            {
                if (!char.IsAsciiLetterOrDigit(character) && !NamePunctuation.Contains(character))
                {
                    throw new ArgumentException("The cookie name has a character that is not permitted.", nameof(name));
                }
            }
        }

        private static void CheckValue(string value)
        {
            if (value == null)
            {
                throw new ArgumentNullException(nameof(value));
            }

            if (value.Length == 0)
            {
                throw new ArgumentException("The value is empty.", nameof(value));
            }

            foreach (var character in value)
            {
                if (!IsCookieValueCharacter(character))
                {
                    throw new ArgumentException("The value has a character that is not a cookie-value character.", nameof(value));
                }
            }

            if (TryReadMarker(value, out _, out _))
            {
                throw new ArgumentException("The value is a marker.", nameof(value));
            }
        }

        // The cookie-value characters of RFC 6265: printable ASCII without
        // the space, `"`, `,`, `;` and `\`.
        private static bool IsCookieValueCharacter(char character)
        {
            return character == '!'
                || (character >= '#' && character <= '+')
                || (character >= '-' && character <= ':')
                || (character >= '<' && character <= '[')
                || (character >= ']' && character <= '~');
        }

        private static bool IsAsciiDigit(char character)
        {
            return character >= '0' && character <= '9';
        }

        // The largest size of one character in a cookie. A framework can
        // percent-encode each character that is not in this set. Such a
        // character then has 3 bytes.
        private static int WeightOf(char character)
        {
            if (char.IsAsciiLetterOrDigit(character) || character == '-' || character == '_' || character == '.')
            {
                return 1;
            }

            return 3;
        }

        private static long Weight(string text)
        {
            var total = 0L;
            foreach (var character in text)
            {
                total += WeightOf(character);
            }

            return total;
        }

        private static string ChunkName(string name, int index)
        {
            return name + Separator + index.ToString(CultureInfo.InvariantCulture);
        }

        // Gives the first 16 hexadecimal characters of the SHA-256 digest of
        // the UTF-8 form of the text.
        private static string TagOf(string text)
        {
            var digest = SHA256.HashData(Encoding.UTF8.GetBytes(text));
            return Convert.ToHexString(digest, 0, TagLength / 2).ToLowerInvariant();
        }

        // A text with a surrogate that has no pair has no UTF-8 form.
        private static bool HasUtf8Form(string text)
        {
            for (var index = 0; index < text.Length; index++)
            {
                if (char.IsLowSurrogate(text[index]))
                {
                    return false;
                }

                if (char.IsHighSurrogate(text[index]))
                {
                    index++;
                    if (index == text.Length || !char.IsLowSurrogate(text[index]))
                    {
                        return false;
                    }
                }
            }

            return true;
        }

        // Reads the marker `chunks-N-T`. N has 1 to 3 ASCII digits, and its
        // first digit is not `0`. T has exactly 16 characters of `0` to `9`
        // and `a` to `f`. Each other text is not a marker.
        private static bool TryReadMarker(string text, out int count, out string tag)
        {
            count = 0;
            tag = string.Empty;
            if (!text.StartsWith(MarkerPrefix, StringComparison.Ordinal))
            {
                return false;
            }

            var hyphen = text.IndexOf('-', MarkerPrefix.Length);
            var digits = hyphen - MarkerPrefix.Length;
            if (digits < 1 || digits > 3 || text.Length != hyphen + 1 + TagLength || text[MarkerPrefix.Length] == '0')
            {
                return false;
            }

            for (var index = MarkerPrefix.Length; index < hyphen; index++)
            {
                if (!IsAsciiDigit(text[index]))
                {
                    return false;
                }

                count = (count * 10) + (text[index] - '0');
            }

            for (var index = hyphen + 1; index < text.Length; index++)
            {
                if (!IsAsciiDigit(text[index]) && (text[index] < 'a' || text[index] > 'f'))
                {
                    return false;
                }
            }

            tag = text.Substring(hyphen + 1);
            return true;
        }

        // A cookie name of the session is the name, or the name plus `_`
        // plus one or more ASCII digits. The comparison is exact. It uses no
        // regular expression.
        private static bool IsSessionCookieName(string name, string candidate)
        {
            if (!candidate.StartsWith(name, StringComparison.Ordinal))
            {
                return false;
            }

            if (candidate.Length == name.Length)
            {
                return true;
            }

            if (candidate[name.Length] != Separator || candidate.Length == name.Length + 1)
            {
                return false;
            }

            for (var index = name.Length + 1; index < candidate.Length; index++)
            {
                if (!IsAsciiDigit(candidate[index]))
                {
                    return false;
                }
            }

            return true;
        }

        // Gives each cookie name of the session in the sequence one time, in
        // the sequence of the first occurrence. It does not give a name that
        // is in `written`.
        private static List<string> FindSessionCookieNames(
            string name,
            IEnumerable<string> existingNames,
            HashSet<string>? written)
        {
            var seen = new HashSet<string>(StringComparer.Ordinal);
            var result = new List<string>();
            foreach (var candidate in existingNames)
            {
                if (candidate != null
                    && IsSessionCookieName(name, candidate)
                    && (written == null || !written.Contains(candidate))
                    && seen.Add(candidate))
                {
                    result.Add(candidate);
                }
            }

            return result;
        }
    }
}
