# V7 Migration Guide

This guide lists the breaking changes between `WorkOS.net` 6.8.0 and 7.0.0. For each change, it shows how to update your code.

## At a Glance

- Acronyms in names have a new letter case. For example, `SSOService` is now `SsoService`, and `IpAddress` is now `IPAddress`.
- Version 7.0.0 removes `WorkOSClient.PipesProvider`. Its two methods are now on `WorkOSClient.Pipes`.
- Four Directory Sync methods have a different signature. Four new methods have the signatures of 6.8.0.
- Version 7.0.0 removes `SessionService.ValidAlgorithms`. The JWKS key now controls the signature algorithm.
- Two types have a new name, and some members have a new type.

Most of these changes are new names. A new name does not change the JSON that the SDK sends or reads. JSON property names and enum wire values stay the same.

## How to Upgrade

1. Install version 7.0.0 of the package.

   ```sh
   dotnet add package WorkOS.net --version 7.0.0
   ```

2. Build your application.
3. Correct each build error. The table below shows the applicable section for each message.
4. Read section 4 if your application uses `SessionService`. That section has a change of behavior.
5. Build your application again. Then run your tests.

The compiler reports each new name and each new type as an error.

| Build message | Cause | Section |
| --- | --- | --- |
| `NU1605` | Your project pins a dependency to a lower version. | 6 |
| `CS0246`, `CS0103` | The SDK does not have a type with this name. | 1, 2, 5 |
| `CS1061`, `CS0117` | The type does not have a member with this name. | 1, 2, 4 |
| `CS1503` | A Directory Sync method has a different parameter list. | 3 |
| `CS0029`, `CS0266` | A member has a new type. | 5 |
| `CS0618` | The method is obsolete. This is a warning, not an error. | 3 |

## 1. Acronyms in Names

Version 7.0.0 uses the .NET rule for the letter case of an acronym:

- An acronym of three or more letters has one capital letter.
- The initialism `IP` has two capital letters.

| Text in 6.8.0 | Text in 7.0.0 | Example |
| --- | --- | --- |
| `SSO` | `Sso` | `SSOService` is now `SsoService` |
| `SAML` | `Saml` | `CreateConnectionSAMLOptions` is now `CreateConnectionSamlOptions` |
| `JWT` | `Jwt` | `JWTTemplateResponse` is now `JwtTemplateResponse` |
| `SCIM` | `Scim` | `DirectoryType.OktaSCIMV20` is now `DirectoryType.OktaScimV20` |
| `Ip` | `IP` | `IpAddress` is now `IPAddress` |

The rule changes 49 types, 56 properties, 22 methods and 114 enum members. The appendix lists each one.

The text `OAuth`, `Oidc`, `Mfa`, `Api`, `Url` and `Id` in a name does not change.

### The client accessor and the SSO types

`WorkOSClient.SSO` is now `WorkOSClient.Sso`. Each type name that starts with `SSO` now starts with `Sso`.

#### Before

```csharp
var url = client.SSO.GetAuthorizationUrl(new SSOGetAuthorizationUrlOptions
{
    RedirectUri = "https://example.com/callback",
    Provider = SSOProvider.GoogleOAuth,
});

SSOTokenResponse token = await client.SSO.GetProfileAndTokenAsync(
    new SSOGetProfileAndTokenOptions { Code = code });
```

#### After

```csharp
var url = client.Sso.GetAuthorizationUrl(new SsoGetAuthorizationUrlOptions
{
    RedirectUri = "https://example.com/callback",
    Provider = SsoProvider.GoogleOAuth,
});

SsoTokenResponse token = await client.Sso.GetProfileAndTokenAsync(
    new SsoGetProfileAndTokenOptions { Code = code });
```

A mock or a subclass of the service must also use the new name: `Mock<SsoService>`.

### Properties

| Property in 6.8.0 | Property in 7.0.0 | Types |
| --- | --- | --- |
| `IpAddress` | `IPAddress` | 46 options types and event types. The appendix lists them. |
| `SSO` | `Sso` | `WorkOSClient`, `AuthenticationSsoFailedData`, `AuthenticationSsoStartedData`, `AuthenticationSsoSucceededData`, `AuthenticationSsoTimedOutData` |
| `IdpSSOUrl` | `IdpSsoUrl` | `CreateConnectionSamlOptions`, `PatchConnectionSamlOptions` |
| `SAMLOptions` | `SamlOptions` | `SsoCreateProtocolOptionsSaml`, `SsoPatchProtocolOptionsSaml` |
| `JWTSigningKeyPair` | `JwtSigningKeyPair` | `CreateConnectionOidcOptions` |

#### Before

```csharp
var response = await client.UserManagement.AuthenticateWithCodeAsync(new AuthenticateWithCodeOptions
{
    Code = code,
    IpAddress = remoteIp,
    UserAgent = userAgent,
});
```

#### After

```csharp
var response = await client.UserManagement.AuthenticateWithCodeAsync(new AuthenticateWithCodeOptions
{
    Code = code,
    IPAddress = remoteIp,
    UserAgent = userAgent,
});
```

### Methods

Each method in this table also has an `Async` variant. The `Async` variant has the same change.

| Service | Method in 6.8.0 | Method in 7.0.0 |
| --- | --- | --- |
| `SsoService` | `CreateConnectionSAMLIdpSigningCert` | `CreateConnectionSamlIdpSigningCert` |
| `SsoService` | `CreateConnectionSAMLSpEncryptionCert` | `CreateConnectionSamlSpEncryptionCert` |
| `SsoService` | `CreateConnectionSAMLSpSigningCert` | `CreateConnectionSamlSpSigningCert` |
| `SsoService` | `DeleteConnectionSAMLIdpSigningCert` | `DeleteConnectionSamlIdpSigningCert` |
| `SsoService` | `DeleteConnectionSAMLSpEncryptionCert` | `DeleteConnectionSamlSpEncryptionCert` |
| `SsoService` | `DeleteConnectionSAMLSpSigningCert` | `DeleteConnectionSamlSpSigningCert` |
| `SsoService` | `ListConnectionSAMLIdpSigningCerts` | `ListConnectionSamlIdpSigningCerts` |
| `SsoService` | `ListConnectionSAMLSpEncryptionCerts` | `ListConnectionSamlSpEncryptionCerts` |
| `SsoService` | `ListConnectionSAMLSpSigningCert` | `ListConnectionSamlSpSigningCert` |
| `UserManagementService` | `ListJWTTemplate` | `ListJwtTemplate` |
| `UserManagementService` | `UpdateJWTTemplate` | `UpdateJwtTemplate` |

### Enum members

Enum members follow the same rule. The wire value of each member stays the same.

#### Before

```csharp
if (connection.ConnectionType == ConnectionType.OktaSAML)
{
    // ...
}
```

#### After

```csharp
if (connection.ConnectionType == ConnectionType.OktaSaml)
{
    // ...
}
```

The appendix lists each member that has a new name.

## 2. Pipes Provider Methods

Version 6.8.0 has the accessor `WorkOSClient.PipesProvider` and the class `PipesProviderService`. Version 7.0.0 removes them. `PipesService` now has their two methods.

| Name in 6.8.0 | Name in 7.0.0 |
| --- | --- |
| `client.PipesProvider.ListOrganizationDataIntegrationConfigurations` | `client.Pipes.ListOrganizationDataIntegrationConfigurations` |
| `client.PipesProvider.UpdateOrganizationDataIntegrationConfiguration` | `client.Pipes.UpdateOrganizationDataIntegrationConfiguration` |
| `PipesProviderService` | `PipesService` |
| `PipesProviderListOrganizationDataIntegrationConfigurationsOptions` | `PipesListOrganizationDataIntegrationConfigurationsOptions` |
| `PipesProviderUpdateOrganizationDataIntegrationConfigurationOptions` | `PipesUpdateOrganizationDataIntegrationConfigurationOptions` |

The parameters, the return types and the properties of the two options types do not change.

### Before

```csharp
var configurations = await client.PipesProvider.ListOrganizationDataIntegrationConfigurationsAsync(
    organizationId,
    new PipesProviderListOrganizationDataIntegrationConfigurationsOptions());
```

### After

```csharp
var configurations = await client.Pipes.ListOrganizationDataIntegrationConfigurationsAsync(
    organizationId,
    new PipesListOrganizationDataIntegrationConfigurationsOptions());
```

## 3. Directory Sync Groups and Users

Version 6.8.0 added a `directoryId` parameter to four methods of `DirectorySyncService`. Version 7.0.0 moves those signatures to four new methods. The four old names have the signatures of 6.7.1 again.

If your code uses the 6.8.0 signatures, change each call to the new method name.

| Call in 6.8.0 | Call in 7.0.0 |
| --- | --- |
| `ListGroups(directoryId, options)` | `ListGroupsForDirectory(directoryId, options)` |
| `GetGroup(directoryId, groupId)` | `GetGroupForDirectory(directoryId, groupId)` |
| `ListUsers(directoryId, options)` | `ListUsersForDirectory(directoryId, options)` |
| `GetUser(directoryId, userId)` | `GetUserForDirectory(directoryId, userId)` |
| `ListGroupsAutoPagingAsync(directoryId, options)` | `ListGroupsForDirectoryAutoPagingAsync(directoryId, options)` |
| `ListUsersAutoPagingAsync(directoryId, options)` | `ListUsersForDirectoryAutoPagingAsync(directoryId, options)` |

Each method in the first four rows also has an `Async` variant with the same change.

The two list methods have new options types:

| Options type in 6.8.0 | Options type in 7.0.0 |
| --- | --- |
| `DirectorySyncListGroupsOptions` | `DirectorySyncListGroupsForDirectoryOptions` |
| `DirectorySyncListUsersOptions` | `DirectorySyncListUsersForDirectoryOptions` |

### Before

```csharp
var groups = await client.DirectorySync.ListGroupsAsync(
    directoryId,
    new DirectorySyncListGroupsOptions { User = directoryUserId });

DirectoryUser user = await client.DirectorySync.GetUserAsync(directoryId, directoryUserId);
```

### After

```csharp
var groups = await client.DirectorySync.ListGroupsForDirectoryAsync(
    directoryId,
    new DirectorySyncListGroupsForDirectoryOptions { User = directoryUserId });

DirectoryUser user = await client.DirectorySync.GetUserForDirectoryAsync(directoryId, directoryUserId);
```

### The old method names

In 7.0.0, `ListGroups`, `GetGroup`, `ListUsers` and `GetUser` do not have a `directoryId` parameter:

- `ListGroups(options)` and `ListUsers(options)` use the `Directory` property of the options object as a filter.
- `GetGroup(id)` and `GetUser(id)` have one identifier.
- `ListUsers` and `GetUser` return `DirectoryUserWithGroups`. The methods of 6.8.0 return `DirectoryUser`.

These are the signatures of 6.7.1. For these four methods, a call that compiles with 6.7.1 also compiles with 7.0.0.

Each of these four methods has the `[Obsolete]` attribute, and the compiler gives warning `CS0618` for each call. If your project sets `TreatWarningsAsErrors`, the warning is an error. Use the `ForDirectory` methods in new code.

## 4. Session Verification

Version 7.0.0 removes the property `SessionService.ValidAlgorithms`.

- In 6.8.0, the SDK accepts only the algorithms in `ValidAlgorithms`. If the property has no value, the SDK accepts only `RS256`.
- In 7.0.0, the SDK has no list of algorithm names. The `kid` header of the access token identifies one key in the JWKS. The SDK accepts each algorithm that this key can verify.

Thus 7.0.0 accepts some tokens that 6.8.0 rejects. Examples are a token with `ES256` and a P-256 key, and a token with `RS384` and an RSA key.

The SDK continues to reject these tokens:

- A token with no signature, for example a token with the algorithm `none`.
- A token with a symmetric algorithm, for example `HS256`.
- A token with an algorithm that does not agree with the `alg` member of the key.

Delete each statement that sets or reads `ValidAlgorithms`. `SessionService` has no other option that restricts the algorithms.

### Before

```csharp
var session = new SessionService(client)
{
    ValidAlgorithms = new List<string> { "RS256" },
};

var result = await session.AuthenticateAsync(sessionData, cookiePassword);
```

### After

```csharp
var session = new SessionService(client);

var result = await session.AuthenticateAsync(sessionData, cookiePassword);
```

`ValidIssuer` and `ValidAudience` do not change.

An application binary from a build with 6.8.0 that sets `ValidAlgorithms` throws `System.MissingMethodException` with the 7.0.0 assembly. Compile the application again.

### JWKS requests

Version 7.0.0 has its own cache for the JWKS. Your code does not change for it.

- The SDK reads the JWKS again when a token names a key that the cache does not have. It starts no more than one such read in 30 seconds.
- The SDK reads the JWKS again when the keys in the cache are older than 5 minutes.
- The SDK ignores a JWKS entry that it cannot use. The other keys continue to verify tokens.

In 6.8.0, the `ConfigurationManager` class of Microsoft.IdentityModel controls these reads.

## 5. Types and Members with a New Type

### Two types have a new name

| Type in 6.8.0 | Type in 7.0.0 | Where the SDK uses it |
| --- | --- | --- |
| `RadarListType` | `RadarDetectionListType` | `RadarStandaloneResponse.BlocklistType` |
| `ErrorBodyWithCode` | `ApplicationTokenExchangeFailedDataError` | The `Errors` property of `ErrorBodyWithCodeErrors`, `InvalidRequestParametersErrorBodyWithErrors`, `PasswordStrengthErrorErrorBodyWithErrors` and `UserCreationErrorErrorBodyWithErrors` |

Each new type has the same members and the same wire values as the old type. One member has a new name because of the acronym rule: `RadarListType.IpAddress` is now `RadarDetectionListType.IPAddress`.

### Members with a new type

| Member | Type in 6.8.0 | Type in 7.0.0 |
| --- | --- | --- |
| `AuditLogEvent.OccurredAt` | `DateTimeOffset` | `DateTimeOffset?` |
| `AgentsCreateBlueprintOptions.Permissions` | `List<string>` | `List<OneOf<AgentBlueprintsCreateRequestPermission, string>>` |
| `AgentsUpdateBlueprintOptions.Permissions` | `List<string>` | `List<OneOf<AgentBlueprintsCreateRequestPermission, string>>` |

`AuditLogEvent.OccurredAt` accepts a `DateTimeOffset` value as before. Code that reads the property must now handle `null`.

For `Permissions`, change the type of the list. A string is still a valid item.

#### Before

```csharp
var options = new AgentsCreateBlueprintOptions
{
    Name = "Support agent",
    Permissions = new List<string> { "tickets:read" },
};
```

#### After

```csharp
var options = new AgentsCreateBlueprintOptions
{
    Name = "Support agent",
    Permissions = new List<OneOf<AgentBlueprintsCreateRequestPermission, string>> { "tickets:read" },
};
```

`OneOf` is in the `OneOf` namespace. Add `using OneOf;` to the file.

### Methods with a new return type

| Method | Return type in 6.8.0 | Return type in 7.0.0 |
| --- | --- | --- |
| `AuthorizationService.RemoveOrganizationRolePermission` | `Task` | `Task<Role>` |
| `VaultService.DeleteKv` | `Task` | `Task<DeleteObjectResponse>` |

Each method also has an `Async` variant with the same change.

A call that only uses `await` compiles without a change. A mock or an override of these methods must return the new type.

## 6. Dependency Versions

Version 7.0.0 needs version 8.25.0 or later of these packages. Version 6.8.0 needs version 8.23.0.

- `Microsoft.IdentityModel.Tokens`
- `Microsoft.IdentityModel.Protocols.OpenIdConnect`
- `System.IdentityModel.Tokens.Jwt`

If your project pins one of these packages to a lower version, NuGet reports `NU1605`. Increase the version in your project.

## 7. Items That Do Not Change

- The package targets `net8.0`.
- A client that you build with `WorkOSOptions.ApiKey` works as before.
- `WorkOSOptions.Credentials` is new and optional. It is for workload identity, and the README shows how to use it.
- JSON property names and enum wire values do not change.
- The method names of services other than `SsoService`, `UserManagementService`, `DirectorySyncService` and `PipesProviderService` do not change.

## Appendix: Each New Name

### Types

| Name in 6.8.0 | Name in 7.0.0 |
| --- | --- |
| `AuthenticationSSOFailed` | `AuthenticationSsoFailed` |
| `AuthenticationSSOFailedData` | `AuthenticationSsoFailedData` |
| `AuthenticationSSOFailedDataSSO` | `AuthenticationSsoFailedDataSso` |
| `AuthenticationSSOStarted` | `AuthenticationSsoStarted` |
| `AuthenticationSSOStartedData` | `AuthenticationSsoStartedData` |
| `AuthenticationSSOSucceeded` | `AuthenticationSsoSucceeded` |
| `AuthenticationSSOSucceededData` | `AuthenticationSsoSucceededData` |
| `AuthenticationSSOTimedOut` | `AuthenticationSsoTimedOut` |
| `AuthenticationSSOTimedOutData` | `AuthenticationSsoTimedOutData` |
| `ConnectionSAMLCertificateRenewalRequired` | `ConnectionSamlCertificateRenewalRequired` |
| `ConnectionSAMLCertificateRenewalRequiredData` | `ConnectionSamlCertificateRenewalRequiredData` |
| `ConnectionSAMLCertificateRenewalRequiredDataCertificate` | `ConnectionSamlCertificateRenewalRequiredDataCertificate` |
| `ConnectionSAMLCertificateRenewalRequiredDataCertificateCertificateType` | `ConnectionSamlCertificateRenewalRequiredDataCertificateCertificateType` |
| `ConnectionSAMLCertificateRenewalRequiredDataConnection` | `ConnectionSamlCertificateRenewalRequiredDataConnection` |
| `ConnectionSAMLCertificateRenewed` | `ConnectionSamlCertificateRenewed` |
| `ConnectionSAMLCertificateRenewedData` | `ConnectionSamlCertificateRenewedData` |
| `ConnectionSAMLCertificateRenewedDataCertificate` | `ConnectionSamlCertificateRenewedDataCertificate` |
| `CreateConnectionSAMLOptions` | `CreateConnectionSamlOptions` |
| `InvalidIdpSSOUrlErrorBody` | `InvalidIdpSsoUrlErrorBody` |
| `JWTTemplateResponse` | `JwtTemplateResponse` |
| `MustUseSSOForSelectedOrganizationMessageErrorBody` | `MustUseSsoForSelectedOrganizationMessageErrorBody` |
| `PatchConnectionSAMLOptions` | `PatchConnectionSamlOptions` |
| `SAMLIdpSigningCertificate` | `SamlIdpSigningCertificate` |
| `SAMLIdpSigningCertificateList` | `SamlIdpSigningCertificateList` |
| `SAMLSpEncryptionCertificate` | `SamlSpEncryptionCertificate` |
| `SAMLSpEncryptionCertificateList` | `SamlSpEncryptionCertificateList` |
| `SAMLSpSigningCertificate` | `SamlSpSigningCertificate` |
| `SSOAuthorizeLogoutOptions` | `SsoAuthorizeLogoutOptions` |
| `SSOAuthorizeUrlResponse` | `SsoAuthorizeUrlResponse` |
| `SSOCreateConnectionOptions` | `SsoCreateConnectionOptions` |
| `SSOCreateConnectionSAMLIdpSigningCertOptions` | `SsoCreateConnectionSamlIdpSigningCertOptions` |
| `SSOCreateProtocolOptions` | `SsoCreateProtocolOptions` |
| `SSOCreateProtocolOptionsOidc` | `SsoCreateProtocolOptionsOidc` |
| `SSOCreateProtocolOptionsSAML` | `SsoCreateProtocolOptionsSaml` |
| `SSOGetAuthorizationUrlOptions` | `SsoGetAuthorizationUrlOptions` |
| `SSOGetLogoutUrlOptions` | `SsoGetLogoutUrlOptions` |
| `SSOGetProfileAndTokenOptions` | `SsoGetProfileAndTokenOptions` |
| `SSOGrantType` | `SsoGrantType` |
| `SSOListConnectionsOptions` | `SsoListConnectionsOptions` |
| `SSOLogoutAuthorizeResponse` | `SsoLogoutAuthorizeResponse` |
| `SSOPatchProtocolOptions` | `SsoPatchProtocolOptions` |
| `SSOPatchProtocolOptionsOidc` | `SsoPatchProtocolOptionsOidc` |
| `SSOPatchProtocolOptionsSAML` | `SsoPatchProtocolOptionsSaml` |
| `SSOProvider` | `SsoProvider` |
| `SSORequiredOAuthErrorBodyWithConnectionIdsListEmail` | `SsoRequiredOAuthErrorBodyWithConnectionIdsListEmail` |
| `SSOService` | `SsoService` |
| `SSOTokenResponse` | `SsoTokenResponse` |
| `SSOUpdateConnectionOptions` | `SsoUpdateConnectionOptions` |
| `UserManagementUpdateJWTTemplateOptions` | `UserManagementUpdateJwtTemplateOptions` |

### Types where `IpAddress` is now `IPAddress`

- `ActionAuthenticationDeniedData`
- `ActionUserRegistrationDeniedData`
- `AuthenticateWithCodeOptions`
- `AuthenticateWithDeviceCodeOptions`
- `AuthenticateWithEmailVerificationOptions`
- `AuthenticateWithMagicAuthOptions`
- `AuthenticateWithOrganizationSelectionOptions`
- `AuthenticateWithPasswordOptions`
- `AuthenticateWithRadarEmailChallengeOptions`
- `AuthenticateWithRadarSmsChallengeOptions`
- `AuthenticateWithRefreshTokenOptions`
- `AuthenticateWithTotpOptions`
- `AuthenticationEmailVerificationFailedData`
- `AuthenticationEmailVerificationSucceededData`
- `AuthenticationMagicAuthFailedData`
- `AuthenticationMagicAuthSucceededData`
- `AuthenticationMfaFailedData`
- `AuthenticationMfaSucceededData`
- `AuthenticationOAuthFailedData`
- `AuthenticationOAuthSucceededData`
- `AuthenticationPasskeyFailedData`
- `AuthenticationPasskeySucceededData`
- `AuthenticationPasswordFailedData`
- `AuthenticationPasswordSucceededData`
- `AuthenticationRadarRiskDetectedData`
- `AuthenticationReauthenticationSucceededData`
- `AuthenticationSsoFailedData`
- `AuthenticationSsoStartedData`
- `AuthenticationSsoSucceededData`
- `AuthenticationSsoTimedOutData`
- `AuthorizationCodeSessionAuthenticateRequest`
- `DeviceCodeSessionAuthenticateRequest`
- `EmailCompletionSessionAuthenticateRequest`
- `EmailVerificationCodeSessionAuthenticateRequest`
- `MagicAuthCodeSessionAuthenticateRequest`
- `MfaTotpSessionAuthenticateRequest`
- `OrganizationSelectionSessionAuthenticateRequest`
- `PasswordSessionAuthenticateRequest`
- `RadarCreateAttemptOptions`
- `RadarEmailChallengeCodeSessionAuthenticateRequest`
- `RadarSmsChallengeCodeSessionAuthenticateRequest`
- `RefreshTokenSessionAuthenticateRequest`
- `SessionCreatedData`
- `UserManagementCreateMagicAuthOptions`
- `UserManagementCreateOptions`
- `UserManagementCreateRadarChallengeOptions`

### Enum members

**`ConnectionActivatedDataConnectionType`, `ConnectionType`, `ConnectionsConnectionType`**

| Member in 6.8.0 | Member in 7.0.0 |
| --- | --- |
| `Auth0SAML` | `Auth0Saml` |
| `AzureSAML` | `AzureSaml` |
| `CasSAML` | `CasSaml` |
| `ClassLinkSAML` | `ClassLinkSaml` |
| `CloudflareSAML` | `CloudflareSaml` |
| `CyberArkSAML` | `CyberArkSaml` |
| `DuoSAML` | `DuoSaml` |
| `GenericSAML` | `GenericSaml` |
| `GoogleSAML` | `GoogleSaml` |
| `JumpCloudSAML` | `JumpCloudSaml` |
| `KeycloakSAML` | `KeycloakSaml` |
| `LastPassSAML` | `LastPassSaml` |
| `MiniOrangeSAML` | `MiniOrangeSaml` |
| `NetIqSAML` | `NetIqSaml` |
| `OktaSAML` | `OktaSaml` |
| `OneLoginSAML` | `OneLoginSaml` |
| `OracleSAML` | `OracleSaml` |
| `PingFederateSAML` | `PingFederateSaml` |
| `PingOneSAML` | `PingOneSaml` |
| `RipplingSAML` | `RipplingSaml` |
| `SalesforceSAML` | `SalesforceSaml` |
| `ShibbolethGenericSAML` | `ShibbolethGenericSaml` |
| `ShibbolethSAML` | `ShibbolethSaml` |
| `SimpleSAMLPhpSAML` | `SimpleSamlPhpSaml` |
| `VMwareSAML` | `VMwareSaml` |

**`DirectoryType`, `DsyncActivatedDataType`**

| Member in 6.8.0 | Member in 7.0.0 |
| --- | --- |
| `AzureSCIMV20` | `AzureScimV20` |
| `CyberarkSCIMV20` | `CyberarkScimV20` |
| `GenericSCIMV20` | `GenericScimV20` |
| `JumpCloudSCIMV20` | `JumpCloudScimV20` |
| `OktaSCIMV20` | `OktaScimV20` |
| `OneloginSCIMV20` | `OneloginScimV20` |
| `PingfederateSCIMV20` | `PingfederateScimV20` |
| `RipplingSCIMV20` | `RipplingScimV20` |
| `SailpointSCIMV20` | `SailpointScimV20` |

**`ErrorBodyCode`**

| Member in 6.8.0 | Member in 7.0.0 |
| --- | --- |
| `AmbiguousSAMLOptions` | `AmbiguousSamlOptions` |
| `BothSAMLAndOidcOptionsProvided` | `BothSamlAndOidcOptionsProvided` |
| `ConnectionIsNotSAML` | `ConnectionIsNotSaml` |
| `IncompleteSAMLOptions` | `IncompleteSamlOptions` |
| `InvalidIdpSSOUrl` | `InvalidIdpSsoUrl` |
| `IpAddressRequired` | `IPAddressRequired` |
| `SAMLOptionsRequired` | `SamlOptionsRequired` |

**`CreateWebhookEndpointEvents`**

| Member in 6.8.0 | Member in 7.0.0 |
| --- | --- |
| `AuthenticationSSOFailed` | `AuthenticationSsoFailed` |
| `AuthenticationSSOStarted` | `AuthenticationSsoStarted` |
| `AuthenticationSSOSucceeded` | `AuthenticationSsoSucceeded` |
| `AuthenticationSSOTimedOut` | `AuthenticationSsoTimedOut` |
| `ConnectionSAMLCertificateRenewalRequired` | `ConnectionSamlCertificateRenewalRequired` |
| `ConnectionSAMLCertificateRenewed` | `ConnectionSamlCertificateRenewed` |

**`AuthenticateResponseAuthenticationMethod`, `GenerateLinkIntent`, `InviteItContactIntents`, `RadarStandaloneAssessRequestAuthMethod`, `SessionCreatedDataAuthMethod`**

| Member in 6.8.0 | Member in 7.0.0 |
| --- | --- |
| `SSO` | `Sso` |

**`CreateConnectionOidcOptionsTokenAuthenticationMethod`**

| Member in 6.8.0 | Member in 7.0.0 |
| --- | --- |
| `PrivateKeyJWT` | `PrivateKeyJwt` |

**`ResourceExportCompletedDataResourceType`**

| Member in 6.8.0 | Member in 7.0.0 |
| --- | --- |
| `SCIMLogs` | `ScimLogs` |

**`WidgetSessionTokenScopes`**

| Member in 6.8.0 | Member in 7.0.0 |
| --- | --- |
| `WidgetsSSOManage` | `WidgetsSsoManage` |
