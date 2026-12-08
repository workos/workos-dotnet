# WorkOS.WorkloadIdentity.GitHubActions

GitHub Actions identity token provider for workload identity federation with the [WorkOS .NET SDK](https://github.com/workos/workos-dotnet). A workflow authenticates to WorkOS with the OIDC token GitHub issues for the job, so no API key is stored in the repository.

## Installation

```sh
dotnet add package WorkOS.WorkloadIdentity.GitHubActions
```

## Usage

The workflow or job needs `permissions: id-token: write`.

```csharp
using WorkOS;
using WorkOS.WorkloadIdentity;

var credentials = new WorkloadIdentityCredentials(new WorkloadIdentityCredentialsOptions
{
    ClientId = "client_123",
    TokenUrl = "<the token endpoint for your environment>",
    EnvironmentId = "environment_123", // Optional.
    IdentityTokenProvider = GitHubActions.Create("urn:workos:client:client_123"),
});

var client = new WorkOSClient(new WorkOSOptions { Credentials = credentials });
```

The audience passed to `GitHubActions.Create` is the audience of the client, `urn:workos:client:<client_id>`, which WorkOS sets from the client ID. The provider reads `ACTIONS_ID_TOKEN_REQUEST_URL` and `ACTIONS_ID_TOKEN_REQUEST_TOKEN`, which GitHub sets for the job.

See "Workload identity" in the [SDK README](https://github.com/workos/workos-dotnet#workload-identity) for the settings.
