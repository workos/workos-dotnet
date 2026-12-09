// @oagen-ignore-file
namespace WorkOS
{
    using System;

    /// <summary>
    /// What the SDK tells an <see cref="IIdentityTokenProvider"/> about the identity token
    /// that it needs.
    /// </summary>
    public sealed class IdentityTokenContext
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="IdentityTokenContext"/> class.
        /// The SDK builds the context for each exchange. Build one yourself only to test
        /// a provider.
        /// </summary>
        /// <param name="audience">The audience that the identity token must carry.</param>
        /// <exception cref="ArgumentException">The audience is null, empty or white space.</exception>
        public IdentityTokenContext(string audience)
        {
            if (string.IsNullOrWhiteSpace(audience))
            {
                throw new ArgumentException("An audience is required.", nameof(audience));
            }

            this.Audience = audience;
        }

        /// <summary>
        /// The <c>aud</c> claim that the identity token must carry: the audience of the
        /// client, <c>urn:workos:client:&lt;client_id&gt;</c>. The SDK derives it from
        /// <see cref="WorkloadIdentityCredentialsOptions.ClientId"/>, as the server does.
        /// </summary>
        public string Audience { get; }
    }
}
