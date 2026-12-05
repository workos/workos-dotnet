// @oagen-ignore-file
namespace WorkOS
{
    using System.Collections.Generic;

    /// <summary>The result of <see cref="SessionCookies.SplitSessionCookie"/>.</summary>
    public sealed class SessionCookieSplitResult
    {
        internal SessionCookieSplitResult(
            IReadOnlyList<KeyValuePair<string, string>> cookies,
            IReadOnlyList<string> staleNames)
        {
            this.Cookies = cookies;
            this.StaleNames = staleNames;
        }

        /// <summary>
        /// The cookies to write. The key is the cookie name, and the value is
        /// the cookie value. If the session is in chunks, the chunk cookies
        /// come first, in the sequence of their index. The head cookie is
        /// then the last element.
        /// </summary>
        public IReadOnlyList<KeyValuePair<string, string>> Cookies { get; }

        /// <summary>
        /// The names of the cookies to delete. These are the cookies of the
        /// session in the request that <see cref="Cookies"/> does not write.
        /// Delete each one in the same response that writes
        /// <see cref="Cookies"/>.
        /// </summary>
        public IReadOnlyList<string> StaleNames { get; }
    }
}
