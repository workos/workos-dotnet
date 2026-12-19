# Changelog

## [7.1.0](https://github.com/workos/workos-dotnet/compare/v7.0.0...v7.1.0) (2026-12-19)

* [#362](https://github.com/workos/workos-dotnet/pull/362) feat(generated): regenerate from spec (13 changes)

  **Features**
  * **[directory_sync](https://workos.com/docs/reference/directory-sync)**:
    * Added `authentik scim v2.0` to `DirectoryType`
  * **[multi_factor_auth](https://workos.com/docs/reference/authkit/mfa)**:
    * Added `last_verified_at` to MFA models
  * **[organizations](https://workos.com/docs/reference/organization)**:
    * Added `organization_id` to `OrganizationAuthorizedConnectApplicationListData`
    * Added enum `IssuerTrustsCreateRequestType`
    * Added `not_openai_issuer` to `ErrorBodyCode`
  * **[events](https://workos.com/docs/reference/events)**:
    * Added enum `IssuerTrustType`
  * **[pipes](https://workos.com/docs/reference/pipes)**:
    * Added enum `ConnectedAccountStateReason`
    * Added enum `DataIntegrationsListResponseDataConnectedAccountStateReason`
  * **[sso](https://workos.com/docs/reference/sso)**:
    * Added `KeycloakOIDC` to `ConnectionType`
    * Added `KeycloakOIDC` to `ProfileConnectionType`
    * Added `KeycloakOIDC` to `ConnectionsConnectionType`
    * Added `AuthentikOIDC` to `ConnectionType`
    * Added `AuthentikOIDC` to `ProfileConnectionType`
    * Added `AuthentikOIDC` to `ConnectionsConnectionType`
    * Added `AuthentikSAML` to `ConnectionType`
    * Added `AuthentikSAML` to `ProfileConnectionType`
    * Added `AuthentikSAML` to `ConnectionsConnectionType`
  * **[user_management](https://workos.com/docs/reference/authkit/user)**:
    * Added `organization_id` to `AuthorizedConnectApplicationListData`
    * Added parameter `UserManagementUsersAuthorizedApplications.list.organization_id`
  * **[webhooks](https://workos.com/docs/reference/webhooks)**:
    * Added `authentication_factor.created` to `CreateWebhookEndpointEvents`
    * Added `authentication_factor.deleted` to `CreateWebhookEndpointEvents`
    * Added `authentication_factor.verified` to `CreateWebhookEndpointEvents`
    * Added `authentication_factor.created` to `UpdateWebhookEndpointEvents`
    * Added `authentication_factor.deleted` to `UpdateWebhookEndpointEvents`
    * Added `authentication_factor.verified` to `UpdateWebhookEndpointEvents`

  **Fixes**
  * **[events](https://workos.com/docs/reference/events)**:
    * Updated model `EventSchema`
    * Changed the type of `IssuerTrust.type`
  * **[organizations](https://workos.com/docs/reference/organization)**:
    * Changed the type of `IssuerTrustsCreateRequest.type`
  * **[pipes](https://workos.com/docs/reference/pipes)**:
    * Changed the type of `ConnectedAccount.state_reason`
    * Changed the type of `DataIntegrationsListResponseDataConnectedAccount.state_reason`
    * Updated endpoint `GET /organizations/{organization_id}/connected_accounts/{slug}`
    * Updated endpoint `POST /organizations/{organization_id}/connected_accounts/{slug}`
    * Updated endpoint `PUT /organizations/{organization_id}/connected_accounts/{slug}`
    * Updated endpoint `DELETE /organizations/{organization_id}/connected_accounts/{slug}`
    * Updated endpoint `GET /organizations/{organization_id}/data_providers`
  * **[vault](https://workos.com/docs/reference/vault)**:
    * Updated the documentation of endpoint `POST /vault/v1/keys/data-key`
    * Updated the documentation of endpoint `POST /vault/v1/keys/decrypt`
    * Updated the documentation of endpoint `POST /vault/v1/keys/rekey`

## [7.0.0](https://github.com/workos/workos-dotnet/compare/v6.8.0...v7.0.0) (2026-12-09)

### ⚠ BREAKING CHANGES

* The [v7 migration guide](https://github.com/workos/workos-dotnet/blob/main/docs/V7_MIGRATION_GUIDE.md) shows how to update your code for each breaking change in 7.0.0. Most of the changes are new names for symbols. Acronyms in names have a new letter case: `SSO` is now `Sso`, `SAML` is `Saml`, `JWT` is `Jwt`, `SCIM` is `Scim`, and `Ip` is `IP`. This renames 49 types, 56 properties, 22 methods and 114 enum members. For example, `client.SSO` is now `client.Sso`, and `IpAddress` is now `IPAddress`. To upgrade, build your application and correct each compiler error with the tables in the guide. ([#356](https://github.com/workos/workos-dotnet/issues/356))
* **session:** This release removes `SessionService.ValidAlgorithms`. The JWKS key that the token names now controls the signature algorithm. Delete each statement that sets or reads the property. ([#344](https://github.com/workos/workos-dotnet/issues/344))

### Features

* **session:** accept each JWT algorithm that the JWKS key can verify ([#344](https://github.com/workos/workos-dotnet/issues/344)) ([1f497ec](https://github.com/workos/workos-dotnet/commit/1f497ec2b7638e22d08c785527454595eca1e656))
* **workload-identity:** Add workload identity federation ([#339](https://github.com/workos/workos-dotnet/issues/339)) ([64b15f7](https://github.com/workos/workos-dotnet/commit/64b15f7fa56bdd99f00c9f621d4d8de9b7951180))


### Bug Fixes

* **actions:** Read v1 signatures and send a numeric timestamp ([#354](https://github.com/workos/workos-dotnet/issues/354)) ([497cddd](https://github.com/workos/workos-dotnet/commit/497cdddfe663cccc020829d701efae6c367ca4c5))
* **client:** cap Retry-After wait at 60 seconds ([#345](https://github.com/workos/workos-dotnet/issues/345)) ([857a4e5](https://github.com/workos/workos-dotnet/commit/857a4e5ee77e479dc1e7f152583ebdc76da2539d))
* **client:** Send the cursor when auto-paging has no options ([#349](https://github.com/workos/workos-dotnet/issues/349)) ([6fa0d05](https://github.com/workos/workos-dotnet/commit/6fa0d055fbe961972897c72bad7e209a30b0b308))
* **deps:crypto:** update crypto libraries to 8.25.0 ([#347](https://github.com/workos/workos-dotnet/issues/347)) ([b3cd8c1](https://github.com/workos/workos-dotnet/commit/b3cd8c13e7f1aa886a9d4c304767922c0992bc9d))
* **session:** accept ES256 access tokens and ignore unknown JWKS keys ([#343](https://github.com/workos/workos-dotnet/issues/343)) ([e75da40](https://github.com/workos/workos-dotnet/commit/e75da4078bd7dd60d9c5389bba7cda43a402dcd6))


### Documentation

* Add the v7 migration guide and correct the 7.0.0 release notes ([#356](https://github.com/workos/workos-dotnet/issues/356)) ([3cf3936](https://github.com/workos/workos-dotnet/commit/3cf3936bd21bc8388069aa4a820b2025bc236d01))

* [#340](https://github.com/workos/workos-dotnet/pull/340) feat(generated)!: regenerate from spec (4 changes)

  **⚠️ Breaking**

  The [v7 migration guide](https://github.com/workos/workos-dotnet/blob/main/docs/V7_MIGRATION_GUIDE.md) shows how to update your code for each change.

  * **[directory_sync](https://workos.com/docs/reference/directory-sync)**:
    * Removed the `directoryId` parameter from `DirectorySyncService.ListGroups`, `GetGroup`, `ListUsers` and `GetUser`, and marked each method as obsolete
    * Added `ListGroupsForDirectory`, `GetGroupForDirectory`, `ListUsersForDirectory` and `GetUserForDirectory` with the signatures of 6.8.0
    * Changed the return type of `ListUsers` and `GetUser` from `DirectoryUser` to `DirectoryUserWithGroups`
  * **[radar](https://workos.com/docs/reference/radar)**:
    * Renamed enum `RadarListType` to `RadarDetectionListType`
  * **[user_management](https://workos.com/docs/reference/authkit/user)**:
    * Renamed model `ErrorBodyWithCode` to `ApplicationTokenExchangeFailedDataError`
  * **[agents](https://workos.com/docs/reference/agents)**:
    * Changed the type of `AgentsCreateBlueprintOptions.Permissions` and `AgentsUpdateBlueprintOptions.Permissions` from `List<string>` to `List<OneOf<AgentBlueprintsCreateRequestPermission, string>>`
  * **[audit_logs](https://workos.com/docs/reference/audit-logs)**:
    * Changed the type of `AuditLogEvent.OccurredAt` from `DateTimeOffset` to `DateTimeOffset?`

  **Features**
  * **[agents](https://workos.com/docs/reference/agents)**:
    * Added model `AgentBlueprintScopedPermission`
    * Added model `AgentBlueprintsCreateRequestPermission`
    * Added model `AgentBlueprintsUpdateRequestPermission`
    * Added `scoped_permissions` to `AgentBlueprint`
    * Changed access for `AgentBlueprint.permissions`
    * Changed access for `AgentBlueprintsCreateRequest.permissions`
    * Changed access for `AgentBlueprintsUpdateRequest.permissions`
    * Added enum `AgentBlueprintScopedPermissionInstanceTypes`
    * Added enum `AgentBlueprintsCreateRequestPermissionInstanceTypes`
    * Added enum `AgentBlueprintsUpdateRequestPermissionInstanceTypes`
  * **[audit_logs](https://workos.com/docs/reference/audit-logs)**:
    * Made `AuditLogEvent.occurred_at` optional
  * **[authorization](https://workos.com/docs/reference/fga)**:
    * Added model `PatchRoleAssignmentEntry`
    * Added model `PatchRoleAssignments`
    * Added model `RoleAssignmentUpdateOverlapErrorBody`
    * Added endpoint `PATCH /authorization/organization_memberships/{organization_membership_id}/role_assignments`
  * **[organization_membership](https://workos.com/docs/reference/authkit/organization-membership)**:
    * Added model `EntityNotFoundErrorBodyWithIdsList`
    * Added model `EntityNotFoundErrorBodyWithEntityId`
  * **[organizations](https://workos.com/docs/reference/organization)**:
    * Added model `IssuerTrustsCreateRequest`
    * Added model `IssuerTrustsUpdateRequest`
    * Added `invalid_issuer_metadata` to `ErrorBodyCode`
    * Added `invalid_issuer_url` to `ErrorBodyCode`
    * Added `issuer_already_trusted` to `ErrorBodyCode`
    * Added `not_claude_issuer` to `ErrorBodyCode`
    * Added `organization_already_has_trust` to `ErrorBodyCode`
    * Added `organization_has_idp_managed_ema` to `ErrorBodyCode`
    * Added `organization_without_verified_domain` to `ErrorBodyCode`
    * Added endpoint `POST /organizations/{organization_id}/issuer_trusts`
    * Added endpoint `PATCH /organizations/{organization_id}/issuer_trusts/{id}`
    * Added endpoint `DELETE /organizations/{organization_id}/issuer_trusts/{id}`
    * Added model `IssuerTrustList`
    * Added model `IssuerTrustListListMetadata`
    * Added service `OrganizationsIssuerTrusts`
  * **[events](https://workos.com/docs/reference/events)**:
    * Added model `IssuerTrust`
  * **[pipes](https://workos.com/docs/reference/pipes)**:
    * Added `radar_sms_challenge` to `ErrorBodyCode`
    * Added `entities_not_found` to `ErrorBodyCode`
    * Added `discovery_endpoint_tenant_not_allowed` to `ErrorBodyCode`
    * Added `cannot_remove_group_sourced_role` to `ErrorBodyCode`
    * Added `role_assignment_update_overlap` to `ErrorBodyCode`
  * **[radar](https://workos.com/docs/reference/radar)**:
    * Added model `RadarDetectionList`
    * Added model `RadarDetectionAllowedBy`
    * Added model `RadarDetectionEvidence`
    * Added model `RadarDetection`
    * Added model `RadarDetectionLocation`
    * Added enum `RadarDetectionListType`
    * Added enum `RadarDetectionListAction`
    * Added enum `RadarDetectionControl`
    * Added enum `RadarDetectionVerdict`
    * Added enum `RadarDetectionChallengeType`
    * Added enum `RadarDetectionAction`
    * Added enum `RadarDetectionAuthMethod`
    * Added endpoint `GET /radar/detections/{id}`
    * Added model `RadarSmsChallengeErrorBody`
  * **[user_management](https://workos.com/docs/reference/authkit/user)**:
    * Added endpoint `DELETE /user_management/cors_origins/{id}`
  * **[webhooks](https://workos.com/docs/reference/webhooks)**:
    * Added `connection.saml_certificate_replaced` to `CreateWebhookEndpointEvents`
    * Added `connection.saml_certificate_replaced` to `UpdateWebhookEndpointEvents`
    * Added `issuer_trust.created` to `CreateWebhookEndpointEvents`
    * Added `issuer_trust.deleted` to `CreateWebhookEndpointEvents`
    * Added `issuer_trust.updated` to `CreateWebhookEndpointEvents`
    * Added `issuer_trust.created` to `UpdateWebhookEndpointEvents`
    * Added `issuer_trust.deleted` to `UpdateWebhookEndpointEvents`
    * Added `issuer_trust.updated` to `UpdateWebhookEndpointEvents`
    * Added endpoint `GET /webhook_endpoints/{id}`
    * Added `application.token_exchange_failed` to `CreateWebhookEndpointEvents`
    * Added `application.token_exchange_succeeded` to `CreateWebhookEndpointEvents`
    * Added `application.token_exchange_failed` to `UpdateWebhookEndpointEvents`
    * Added `application.token_exchange_succeeded` to `UpdateWebhookEndpointEvents`

  **Fixes**
  * **[agents](https://workos.com/docs/reference/agents)**:
    * Changed the type of `AgentBlueprintsCreateRequest.permissions`
    * Changed the type of `AgentBlueprintsUpdateRequest.permissions`
  * **[events](https://workos.com/docs/reference/events)**:
    * Updated model `EventSchema`
  * **[organization_membership](https://workos.com/docs/reference/authkit/organization-membership)**:
    * Changed errors for endpoint `POST /user_management/organization_memberships`
  * **[user_management](https://workos.com/docs/reference/authkit/user)**:
    * Changed errors for endpoint `POST /user_management/authenticate`
    * Changed errors for endpoint `POST /user_management/users`

* [#342](https://github.com/workos/workos-dotnet/pull/342) feat(generated): regenerate from spec (6 changes)

  **Features**
  * **[agents](https://workos.com/docs/reference/agents)**:
    * Added endpoint `GET /agents/registrations`
  * **[organization_membership](https://workos.com/docs/reference/authkit/organization-membership)**:
    * Added model `InvalidOrganizationMembershipErrorBody`
  * **[user_management](https://workos.com/docs/reference/authkit/user)**:
    * Added `organization_id` to `UserManagementLoginRequest`
    * Added endpoint `GET /user_management/users/identities/{provider}/{idp_id}`
  * **[organizations](https://workos.com/docs/reference/organization)**:
    * Added `invalid_organization_membership` to `ErrorBodyCode`
    * Added `radar_email_challenge` to `ErrorBodyCode`
  * **[radar](https://workos.com/docs/reference/radar)**:
    * Added model `RadarEmailChallengeErrorBody`

  **Fixes**
  * **[connect](https://workos.com/docs/reference/workos-connect/standalone)**:
    * Changed errors for endpoint `POST /authkit/oauth2/complete`
  * **[user_management](https://workos.com/docs/reference/authkit/user)**:
    * Changed errors for endpoint `POST /user_management/authenticate`

* [#350](https://github.com/workos/workos-dotnet/pull/350) feat(generated)!: regenerate from spec (17 changes)

  **⚠️ Breaking**

  The [v7 migration guide](https://github.com/workos/workos-dotnet/blob/main/docs/V7_MIGRATION_GUIDE.md) lists each old name and its new name.

  * **names**:
    * Changed the letter case of acronyms in names: `SSO` to `Sso`, `SAML` to `Saml`, `JWT` to `Jwt`, `SCIM` to `Scim`, and `Ip` to `IP`
    * This change renamed 49 types, 56 properties, 22 methods and 114 enum members
    * JSON property names and enum wire values did not change
  * **[sso](https://workos.com/docs/reference/sso)**:
    * Renamed `WorkOSClient.SSO` to `WorkOSClient.Sso`
    * Renamed service `SSOService` to `SsoService`
    * Renamed each type that starts with `SSO`, for example `SSOGetAuthorizationUrlOptions` to `SsoGetAuthorizationUrlOptions` and `SSOProvider` to `SsoProvider`
    * Renamed each type that starts with `SAML`, for example `SAMLIdpSigningCertificate` to `SamlIdpSigningCertificate`
    * Renamed the certificate methods of `SsoService`, for example `CreateConnectionSAMLIdpSigningCert` to `CreateConnectionSamlIdpSigningCert`
    * Renamed properties `IdpSSOUrl`, `SAMLOptions` and `JWTSigningKeyPair` to `IdpSsoUrl`, `SamlOptions` and `JwtSigningKeyPair`
    * Renamed the `SAML` members of `ConnectionType`, for example `OktaSAML` to `OktaSaml`
  * **[user_management](https://workos.com/docs/reference/authkit/user)**:
    * Renamed property `IpAddress` to `IPAddress` on 46 options types and event types
    * Renamed methods `ListJWTTemplate` and `UpdateJWTTemplate` to `ListJwtTemplate` and `UpdateJwtTemplate`
    * Renamed model `JWTTemplateResponse` to `JwtTemplateResponse`
  * **[directory_sync](https://workos.com/docs/reference/directory-sync)**:
    * Renamed the `SCIM` members of `DirectoryType`, for example `OktaSCIMV20` to `OktaScimV20`
  * **[events](https://workos.com/docs/reference/events)**:
    * Renamed the event models `AuthenticationSSO*` to `AuthenticationSso*`
    * Renamed the event models `ConnectionSAMLCertificate*` to `ConnectionSamlCertificate*`
  * **[pipes](https://workos.com/docs/reference/pipes)**:
    * Removed `WorkOSClient.PipesProvider` and service `PipesProviderService`
    * Moved `ListOrganizationDataIntegrationConfigurations` and `UpdateOrganizationDataIntegrationConfiguration` to `PipesService`
    * Renamed the options types of these two methods from `PipesProvider*Options` to `Pipes*Options`
  * **[authorization](https://workos.com/docs/reference/fga)**:
    * Changed the return type of `RemoveOrganizationRolePermission` from `Task` to `Task<Role>`
  * **[vault](https://workos.com/docs/reference/vault)**:
    * Changed the return type of `DeleteKv` from `Task` to `Task<DeleteObjectResponse>`

  **Features**
  * **[agents](https://workos.com/docs/reference/agents)**:
    * Added model `ClaimViewResponseAgentClient`
    * Added model `ClaimViewResponseResource`
    * Added model `ClaimViewResponseAgentProfile`
    * Added `agent_client` to `ClaimViewResponse`
    * Added `resource` to `ClaimViewResponse`
    * Added `organization` to `ClaimViewResponse`
    * Added `agent_profiles` to `ClaimViewResponse`
    * Added enum `ClaimViewResponseAgentProfilePermissionsEnforcement`
    * Added `allowed_auth_methods` to `AgentBlueprint`
    * Added `allowed_auth_methods` to `AgentBlueprintsCreateRequest`
    * Added `allowed_auth_methods` to `AgentBlueprintsUpdateRequest`
    * Added `revoke_existing_grants` to `AgentBlueprintsUpdateRequest`
    * Added enum `AgentBlueprintAllowedAuthMethods`
    * Added enum `AgentBlueprintsCreateRequestAllowedAuthMethods`
    * Added enum `AgentBlueprintsUpdateRequestAllowedAuthMethods`
    * Changed access for `AgentBlueprintsCreateRequestPermission.instance_types`
    * Changed access for `AgentBlueprintsCreateRequestInvocableAs.instance_types`
    * Changed access for `AgentBlueprintsUpdateRequestPermission.instance_types`
    * Changed access for `AgentBlueprintsUpdateRequestInvocableAs.instance_types`
    * Added `anonymous` to `AgentInstanceType`
    * Added `anonymous` to `AgentBlueprintScopedPermissionInstanceTypes`
    * Added `anonymous` to `AgentBlueprintInvocableAsInstanceTypes`
    * Added `anonymous` to `AgentBlueprintsCreateRequestPermissionInstanceTypes`
    * Added `anonymous` to `AgentBlueprintsCreateRequestInvocableAsInstanceTypes`
    * Added `anonymous` to `AgentBlueprintsUpdateRequestPermissionInstanceTypes`
    * Added `anonymous` to `AgentBlueprintsUpdateRequestInvocableAsInstanceTypes`
    * Added `permissions_enforcement` to `AgentBlueprint`
    * Added `permissions_enforcement` to `AgentBlueprintsCreateRequest`
    * Added `permissions_enforcement` to `AgentBlueprintsUpdateRequest`
    * Added enum `AgentBlueprintPermissionsEnforcement`
    * Added enum `AgentBlueprintsCreateRequestPermissionsEnforcement`
    * Added enum `AgentBlueprintsUpdateRequestPermissionsEnforcement`
    * Added `application_grant_id` to `AgentTokenValidation`
  * **[organizations](https://workos.com/docs/reference/organization)**:
    * Added endpoint `GET /organizations/{organizationId}/data_integration_configurations`
    * Added endpoint `PUT /organizations/{organizationId}/data_integration_configurations/{slug}`
    * Added `insufficient_scope` to `ErrorBodyCode`
    * Added `auth_method_not_allowed` to `ErrorBodyCode`
    * Added `grant_revoked` to `ErrorBodyCode`
    * Added `protected_resource_in_use` to `ErrorBodyCode`
    * Added `duplicate_logout_uri` to `ErrorBodyCode`
    * Added `invalid_logout_uri` to `ErrorBodyCode`
    * Added `invalid_wildcard_logout_uri` to `ErrorBodyCode`
    * Added `default_redirect_uri_required` to `ErrorBodyCode`
    * Added `wildcard_default_redirect_uri_not_allowed` to `ErrorBodyCode`
  * **data_integrations**:
    * Added service `DataIntegrations`
  * **[pipes](https://workos.com/docs/reference/pipes)**:
    * Added `none` to `CustomProviderDefinitionAuthenticateVia`
    * Added `none` to `UpdateCustomProviderDefinitionAuthenticateVia`
    * Added `none` to `DataIntegrationCustomProviderAuthenticateVia`
  * **[protected_resources](https://workos.com/docs/reference/protected-resource)**:
    * Added endpoint `PUT /protected_resources/{id}/agent_blueprints/{agent_blueprint_id}`
    * Added endpoint `DELETE /protected_resources/{id}/agent_blueprints/{agent_blueprint_id}`
    * Added model `ProtectedResourcePermission`
    * Added model `ProtectedResourcePermissionList`
    * Added model `ProtectedResourcePermissionListListMetadata`
    * Added model `ProtectedResourcesCreateRequestPermission`
    * Added model `ProtectedResourcesLinkPermissionsRequest`
    * Added model `ProtectedResourcesLinkPermissionsRequestPermission`
    * Added model `ProtectedResourcesLinkPermissionRequest`
    * Added `permissions` to `ProtectedResourcesCreateRequest`
    * Added enum `ProtectedResourcePermissionKind`
    * Added enum `ProtectedResourcesCreateRequestPermissionKind`
    * Added enum `ProtectedResourcesLinkPermissionsRequestPermissionKind`
    * Added enum `ProtectedResourcesLinkPermissionRequestKind`
    * Added endpoint `GET /protected_resources/{id}/permissions`
    * Added endpoint `POST /protected_resources/{id}/permissions`
    * Added endpoint `PUT /protected_resources/{id}/permissions/{permission_slug}`
    * Added endpoint `DELETE /protected_resources/{id}/permissions/{permission_slug}`
    * Added model `ProtectedResourceList`
    * Added model `ProtectedResourceListListMetadata`
    * Added model `ProtectedResourcesCreateRequest`
    * Added model `ProtectedResourcesUpdateRequest`
    * Added enum `ProtectedResourcesCreateRequestKind`
    * Added service `ProtectedResources`
  * **[user_management](https://workos.com/docs/reference/authkit/user)**:
    * Added model `InvalidLogoutUriErrorBody`
    * Added model `InvalidWildcardLogoutUriErrorBody`
    * Added model `LogoutUri`
    * Added model `LogoutUrisCreateRequest`
    * Added service `UserManagementLogoutUris`
    * Added model `DefaultRedirectUriRequiredErrorBody`
    * Added model `WildcardDefaultRedirectUriNotAllowedErrorBody`
    * Added model `UpdateRedirectUri`
    * Added endpoint `GET /user_management/redirect_uris/{id}`
    * Added endpoint `PATCH /user_management/redirect_uris/{id}`
  * **[vault](https://workos.com/docs/reference/vault)**:
    * Added model `DeleteVaultKeyResponse`
    * Added model `UpdateVaultKeyRequest`
    * Added model `UpdateVaultKeyResponse`
    * Added model `VaultKey`
    * Added model `VaultKeyListResponse`
    * Added model `VaultKeyMetadataRequest`
    * Added model `VaultKeyMetadataResponse`
    * Added model `VaultKeyRotation`
    * Added model `VaultKeySummary`
    * Added enum `VaultKeyProvider`
    * Added enum `VaultKeySummaryProvider`
    * Added endpoint `GET /vault/v1/keys`
    * Added endpoint `PUT /vault/v1/keys/metadata`
    * Added endpoint `GET /vault/v1/keys/{id}`
    * Added endpoint `PUT /vault/v1/keys/{id}`
    * Added endpoint `DELETE /vault/v1/keys/{id}`
  * **[webhooks](https://workos.com/docs/reference/webhooks)**:
    * Added model `InsufficientScopeErrorBodyWithRequiredScope`
    * Made `WebhookEndpoint.secret` optional
    * Changed errors for endpoint `POST /webhook_endpoints`
    * Changed errors for endpoint `PATCH /webhook_endpoints/{id}`
    * Added `agent.identity.deleted` to `CreateWebhookEndpointEvents`
    * Added `agent.identity.merged` to `CreateWebhookEndpointEvents`
    * Added `agent.identity.deleted` to `UpdateWebhookEndpointEvents`
    * Added `agent.identity.merged` to `UpdateWebhookEndpointEvents`
    * Added `protected_resource.created` to `CreateWebhookEndpointEvents`
    * Added `protected_resource.deleted` to `CreateWebhookEndpointEvents`
    * Added `protected_resource.updated` to `CreateWebhookEndpointEvents`
    * Added `protected_resource.created` to `UpdateWebhookEndpointEvents`
    * Added `protected_resource.deleted` to `UpdateWebhookEndpointEvents`
    * Added `protected_resource.updated` to `UpdateWebhookEndpointEvents`

  **Fixes**
  * **[agents](https://workos.com/docs/reference/agents)**:
    * Changed the type of `ClaimViewResponse.user_code`
  * **[events](https://workos.com/docs/reference/events)**:
    * Updated model `EventSchema`
  * **[protected_resources](https://workos.com/docs/reference/protected-resource)**:
    * Changed errors for endpoint `DELETE /protected_resources/{id}`
  * **[sso](https://workos.com/docs/reference/sso)**:
    * Updated endpoint `GET /sso/authorize`
    * Updated endpoint `GET /sso/logout`
    * Updated endpoint `GET /sso/profile`
  * **[user_management](https://workos.com/docs/reference/authkit/user)**:
    * Updated model `AuthorizationCodeSessionAuthenticateRequest`
    * Updated model `RefreshTokenSessionAuthenticateRequest`
    * Updated model `DeviceCodeSessionAuthenticateRequest`
    * Updated endpoint `GET /sso/jwks/{clientId}`
    * Updated endpoint `GET /user_management/authorize`
    * Updated endpoint `POST /user_management/authorize/device`
    * Updated endpoint `GET /user_management/sessions/logout`

* [#357](https://github.com/workos/workos-dotnet/pull/357) feat(generated): regenerate from spec (3 changes)

  **Features**
  * **[organizations](https://workos.com/docs/reference/organization)**:
    * Added `deprecated_events` to `ErrorBodyCode`
  * **[webhooks](https://workos.com/docs/reference/webhooks)**:
    * Added model `DeprecatedEventsErrorBody`

  **Fixes**
  * **[webhooks](https://workos.com/docs/reference/webhooks)**:
    * Changed errors for endpoint `POST /webhook_endpoints`
    * Changed errors for endpoint `PATCH /webhook_endpoints/{id}`

## [6.8.0](https://github.com/workos/workos-dotnet/compare/v6.7.1...v6.8.0) (2026-11-13)

* [#334](https://github.com/workos/workos-dotnet/pull/334) feat(generated)!: regenerate from spec (2 changes)

  **⚠️ Breaking**
  * **[directory_sync](https://workos.com/docs/reference/directory-sync)**:
    * Added parameter `Directories.find.directoryId`
    * Added parameter `Directories.find.groupId`
    * Removed parameter `Directories.find.id`
    * Changed path for endpoint `GET /directories/{directoryId}/groups/{groupId}`
    * Changed server default for parameter `DirectoryGroups.list`
    * Changed server default for parameter `DirectoryGroups.find`
    * Changed server default for parameter `DirectoryUsers.list`
    * Changed server default for parameter `DirectoryUsers.find`

  **Features**
  * **[directory_sync](https://workos.com/docs/reference/directory-sync)**:
    * Added endpoint `GET /directories/{id}`
    * Added endpoint `GET /directories/{directoryId}/groups`
    * Added endpoint `GET /directories/{directoryId}/users`
    * Added endpoint `GET /directories/{directoryId}/users/{userId}`
  * **[multi_factor_auth](https://workos.com/docs/reference/authkit/mfa)**:
    * Added model `TooManyFailedVerificationAttemptsErrorBodyWithRetryAfter`
    * Changed errors for endpoint `POST /auth/challenges/{id}/verify`
  * **[pipes](https://workos.com/docs/reference/pipes)**:
    * Added `config` to `CreateOrganizationConnectedAccount`
    * Added `metadata` to `CreateOrganizationConnectedAccount`
    * Added `config` to `OrganizationConnectedAccount`
    * Added `config` to `CreateConnectedAccount`
    * Added `metadata` to `CreateConnectedAccount`
    * Added `config` to `ConnectedAccountInput`
    * Added `too_many_failed_verification_attempts` to `ErrorBodyCode`
    * Added `ip_address_required` to `ErrorBodyCode`
    * Added enum `PipesProviderOwnership`
    * Added parameter `PipesProvider.listForOrganization.ownership`
    * Changed errors for endpoint `GET /organizations/{organizationId}/data_integration_configurations`
    * Added parameter `PipesProvider.configure.ownership`
  * **[user_management](https://workos.com/docs/reference/authkit/user)**:
    * Added `radar_detection_id` to `PolicyDeniedErrorBody`
  * **[webhooks](https://workos.com/docs/reference/webhooks)**:
    * Added `feature_flags.flag.created` to `CreateWebhookEndpointEvents`
    * Added `feature_flags.flag.updated` to `CreateWebhookEndpointEvents`
    * Added `feature_flags.flag.deleted` to `CreateWebhookEndpointEvents`
    * Added `feature_flags.flag_rule.created` to `CreateWebhookEndpointEvents`
    * Added `feature_flags.flag_rule.updated` to `CreateWebhookEndpointEvents`
    * Added `feature_flags.flag_target.created` to `CreateWebhookEndpointEvents`
    * Added `feature_flags.flag_rule.deleted` to `CreateWebhookEndpointEvents`
    * Added `feature_flags.flag_target.deleted` to `CreateWebhookEndpointEvents`
    * Added `feature_flags.flag.created` to `UpdateWebhookEndpointEvents`
    * Added `feature_flags.flag.updated` to `UpdateWebhookEndpointEvents`
    * Added `feature_flags.flag.deleted` to `UpdateWebhookEndpointEvents`
    * Added `feature_flags.flag_rule.created` to `UpdateWebhookEndpointEvents`
    * Added `feature_flags.flag_rule.updated` to `UpdateWebhookEndpointEvents`
    * Added `feature_flags.flag_target.created` to `UpdateWebhookEndpointEvents`
    * Added `feature_flags.flag_rule.deleted` to `UpdateWebhookEndpointEvents`
    * Added `feature_flags.flag_target.deleted` to `UpdateWebhookEndpointEvents`

  **Fixes**
  * **[directory_sync](https://workos.com/docs/reference/directory-sync)**:
    * Changed response of `Directories.find` from `Directory` to `DirectoryGroup`
    * Updated endpoint `GET /directory_groups`
    * Updated endpoint `GET /directory_groups/{id}`
    * Updated endpoint `GET /directory_users`
    * Updated endpoint `GET /directory_users/{id}`
  * **[events](https://workos.com/docs/reference/events)**:
    * Updated model `EventSchema`
  * **[pipes](https://workos.com/docs/reference/pipes)**:
    * Removed `policy_denied` from `ErrorBodyCode`
  * **[user_management](https://workos.com/docs/reference/authkit/user)**:
    * Changed errors for endpoint `POST /user_management/users`
    * Changed errors for endpoint `POST /user_management/magic_auth`
    * Changed errors for endpoint `POST /user_management/authenticate`

* [#336](https://github.com/workos/workos-dotnet/pull/336) feat(generated): regenerate from spec (1 change)

  **Features**
  * **[sso](https://workos.com/docs/reference/sso)**:
    * Added enum `ConnectionsState`
    * Added parameter `Connections.list.state`

## [6.7.1](https://github.com/workos/workos-dotnet/compare/v6.7.0...v6.7.1) (2026-11-06)


### Bug Fixes

* **session:** Reject non-user access tokens in session cookies ([#332](https://github.com/workos/workos-dotnet/issues/332)) ([334841e](https://github.com/workos/workos-dotnet/commit/334841e59de4a904f7e4589209719db3b2a0d789))

## [6.7.0](https://github.com/workos/workos-dotnet/compare/v6.6.0...v6.7.0) (2026-11-04)

* [#330](https://github.com/workos/workos-dotnet/pull/330) feat(generated)!: regenerate from spec (4 changes)

  **⚠️ Breaking**
  * **[groups](https://workos.com/docs/reference/groups)**:
    * Removed model `ReplaceGroupMemberships`
    * Removed endpoint `PUT /organizations/{organizationId}/groups/{groupId}/organization-memberships`
  * **[pipes](https://workos.com/docs/reference/pipes)**:
    * Removed model `ConnectedAccountWriteResponse`
    * Removed model `ConnectedAccountWriteResponseWarning`
    * Removed enum `ConnectedAccountWriteResponseConnectionRole`
    * Removed enum `ConnectedAccountWriteResponseAuthMethod`
    * Removed enum `ConnectedAccountWriteResponseState`
    * Removed model `ReauthorizeDataIntegrationsUpsertApiKeyRequest`
    * Removed model `DataIntegrationsUpsertApiKeyRequest2`
    * Removed model `AddDataIntegrationsGetDataIntegrationAuthorizeUrlRequest`
    * Removed model `ReauthorizeDataIntegrationsGetDataIntegrationAuthorizeUrlRequest`
    * Removed model `ReauthorizeDataIntegrationsUpsertClientCredentialsRequest`
    * Removed model `DataIntegrationsUpsertClientCredentialsRequest2`
    * Removed enum `ReauthorizeDataIntegrationsUpsertApiKeyRequestConnectionOwner`
    * Removed enum `DataIntegrationsUpsertApiKeyRequest2ConnectionOwner`
    * Removed enum `AddDataIntegrationsGetDataIntegrationAuthorizeUrlRequestConnectionOwner`
    * Removed enum `ReauthorizeDataIntegrationsGetDataIntegrationAuthorizeUrlRequestConnectionOwner`
    * Removed enum `ReauthorizeDataIntegrationsUpsertClientCredentialsRequestConnectionOwner`
    * Removed enum `DataIntegrationsUpsertClientCredentialsRequest2ConnectionOwner`

  **Features**
  * **[admin_portal](https://workos.com/docs/reference/admin-portal)**:
    * Added `action_denied` to `ErrorBodyCode`
    * Added `group_membership_update_overlap` to `ErrorBodyCode`
  * **[connect](https://workos.com/docs/reference/workos-connect/standalone)**:
    * Added `cors_origins` to Connect models
  * **[events](https://workos.com/docs/reference/events)**:
    * Changed parameter `Events.list.range_start`
    * Changed parameter `Events.list.range_end`
  * **[groups](https://workos.com/docs/reference/groups)**:
    * Added model `PatchGroupMemberships`
    * Added endpoint `PATCH /organizations/{organizationId}/groups/{groupId}/organization-memberships`
    * Added model `ReplaceGroupMemberships`
    * Added endpoint `PUT /organizations/{organizationId}/groups/{groupId}/organization-memberships`
  * **[organizations](https://workos.com/docs/reference/organization)**:
    * Changed errors for endpoint `POST /organizations/{organization_id}/it_contacts/{contact_id}/invite`
  * **[pipes](https://workos.com/docs/reference/pipes)**:
    * Added model `DataIntegrationFinishConnectionResponse`
    * Added model `DataIntegrationsFinishConnectionRequest`
    * Added model `DataIntegrationsFinishConnectionError400`
    * Added model `DataIntegrationsFinishConnectionError4002`
    * Added model `DataIntegrationsFinishConnectionError403`
    * Added model `DataIntegrationsGetDataIntegrationAuthorizeUrlError4002`
    * Added `completion` to `DataIntegrationAuthorizeUrlResponse`
    * Added `code_challenge` to `DataIntegrationsGetDataIntegrationAuthorizeUrlRequest`
    * Added `code_challenge_method` to `DataIntegrationsGetDataIntegrationAuthorizeUrlRequest`
    * Added `code` to `DataIntegrationsGetDataIntegrationAuthorizeUrlError400`
    * Added enum `DataIntegrationsFinishConnectionError400Code`
    * Added enum `DataIntegrationsGetDataIntegrationAuthorizeUrlError400Code`
    * Added endpoint `POST /data-integrations/finish`
    * Added model `ConnectedAccountWarning`
    * Added model `DataIntegrationsListResponseDataConnectedAccountWarning`
    * Added `warnings` to `ConnectedAccount`
    * Added `warnings` to `DataIntegrationsListResponseDataConnectedAccount`
    * Added `connection_intent` to `DataIntegrationsUpsertApiKeyRequest`
    * Added `connected_account_id` to `DataIntegrationsUpsertApiKeyRequest`
    * Added `connection_intent` to `DataIntegrationsGetDataIntegrationAuthorizeUrlRequest`
    * Added `connected_account_id` to `DataIntegrationsGetDataIntegrationAuthorizeUrlRequest`
    * Added `connection_intent` to `DataIntegrationsUpsertClientCredentialsRequest`
    * Added `connected_account_id` to `DataIntegrationsUpsertClientCredentialsRequest`
    * Added enum `DataIntegrationsGetDataIntegrationAuthorizeUrlRequestConnectionIntent`
  * **[user_management](https://workos.com/docs/reference/authkit/user)**:
    * Added model `SendVerificationEmail`
    * Added `locale` to `CreateMagicCodeAndReturn`
    * Added `locale` to `CreatePasswordResetToken`
    * Added `locale` to `SendEmailChange`
    * Added enum `CreateMagicCodeAndReturnLocale`
    * Added enum `SendVerificationEmailLocale`
    * Added enum `CreatePasswordResetTokenLocale`
    * Added enum `SendEmailChangeLocale`
  * **[widgets](https://workos.com/docs/reference/widgets)**:
    * Added `widgets:user-api-keys:manage-self` to `WidgetSessionTokenScopes`
    * Added `widgets:user-api-keys:manage-all` to `WidgetSessionTokenScopes`

  **Fixes**
  * **[organizations](https://workos.com/docs/reference/organization)**:
    * Changed errors for endpoint `POST /organizations/{organization_id}/it_contacts/{contact_id}/invite`
  * **[pipes](https://workos.com/docs/reference/pipes)**:
    * Changed the type of `DataIntegrationsGetDataIntegrationAuthorizeUrlError400.message`
    * Changed errors for endpoint `POST /data-integrations/{slug}/authorize`
    * Changed response of `Pipes.createApiKeyConnection` from `ConnectedAccountWriteResponse` to `ConnectedAccount`
    * Changed response of `Pipes.upsertApiKey` from `ConnectedAccountWriteResponse` to `ConnectedAccount`
    * Changed response of `Pipes.createClientCredentialsConnection` from `ConnectedAccountWriteResponse` to `ConnectedAccount`
    * Changed response of `Pipes.upsertClientCredentials` from `ConnectedAccountWriteResponse` to `ConnectedAccount`
    * Changed response of `OrganizationsDataProviders.createOrganizationDataInstallation` from `ConnectedAccountWriteResponse` to `ConnectedAccount`
    * Changed response of `OrganizationsDataProviders.updateOrganizationDataInstallation` from `ConnectedAccountWriteResponse` to `ConnectedAccount`
    * Changed response of `UserManagementDataProviders.createUserDataInstallation` from `ConnectedAccountWriteResponse` to `ConnectedAccount`
    * Changed response of `UserManagementDataProviders.updateUserDataInstallation` from `ConnectedAccountWriteResponse` to `ConnectedAccount`
    * Changed request body for `Pipes.upsertApiKey`
    * Changed request body for `Pipes.getDataIntegrationAuthorizeUrl`
    * Changed request body for `Pipes.upsertClientCredentials`
  * **[sso](https://workos.com/docs/reference/sso)**:
    * Changed errors for endpoint `POST /sso/logout/authorize`
  * **[user_management](https://workos.com/docs/reference/authkit/user)**:
    * Changed errors for endpoint `POST /user_management/authenticate`
    * Changed request body for `UserManagementUsers.sendVerificationEmail`
    * Changed errors for endpoint `POST /user_management/users/{id}/email_verification/send`
    * Changed errors for endpoint `POST /user_management/invitations`
    * Changed errors for endpoint `POST /user_management/invitations/{id}/resend`
    * Changed errors for endpoint `POST /user_management/waitlist_entries/{id}/approve`

## [6.6.0](https://github.com/workos/workos-dotnet/compare/v6.5.0...v6.6.0) (2026-10-19)

### Miscellaneous Chores

* release 6.6.0 ([7eb65ae](https://github.com/workos/workos-dotnet/commit/7eb65aec33bf0bad8eaf293f0d968695b4d63db6))

* [#326](https://github.com/workos/workos-dotnet/pull/326) feat(generated)!: regenerate from spec (1 change)

  **Features**
  * **[agents](https://workos.com/docs/reference/agents)**:
    * Added `revoked_at` to `AgentRegistration`
    * Added endpoint `POST /agents/registrations/{id}/revoke`

## [6.5.0](https://github.com/workos/workos-dotnet/compare/v6.4.0...v6.5.0) (2026-10-16)

### Features

* Evaluate feature flags locally from cached configuration ([#318](https://github.com/workos/workos-dotnet/issues/318)) ([34a1b81](https://github.com/workos/workos-dotnet/commit/34a1b814fa5f11b1111fe829220b48c9234b8e6e))
* **feature-flags:** Add change events, polling state, flag inspection, and refresh stats to the runtime client ([#324](https://github.com/workos/workos-dotnet/issues/324)) ([f72e0fd](https://github.com/workos/workos-dotnet/commit/f72e0fdcfa69f04b18965422d893bec283bba6fb))

* [#314](https://github.com/workos/workos-dotnet/pull/314) feat(generated): regenerate from spec

  **Features**
  * **[user_management](https://workos.com/docs/reference/authkit/user)**:
    * Added model `UserRoleAssignmentSourceGroup`
    * Added `group` to `UserRoleAssignmentSource`

* [#320](https://github.com/workos/workos-dotnet/pull/320) feat(generated): regenerate from spec (8 changes)

  **⚠️ Breaking**
  * **[pipes](https://workos.com/docs/reference/pipes)**:
    * Removed model `AddDataIntegrationsUpsertApiKeyRequest`
    * Removed model `AddDataIntegrationsUpsertClientCredentialsRequest`
    * Removed enum `AddDataIntegrationsUpsertApiKeyRequestConnectionOwner`
    * Removed enum `AddDataIntegrationsUpsertClientCredentialsRequestConnectionOwner`

  **Features**
  * **[admin_portal](https://workos.com/docs/reference/admin-portal)**:
    * Added model `RevokeLink`
    * Added `external_user_id` to `GenerateLink`
    * Added endpoint `POST /portal/revoke_link`
    * Changed errors for endpoint `POST /portal/generate_link`
  * **[agents](https://workos.com/docs/reference/agents)**:
    * Added model `AgentBlueprintInvocableAs`
    * Added model `AgentBlueprintsCreateRequestInvocableAs`
    * Added model `AgentBlueprintsUpdateRequestInvocableAs`
    * Added `invocable_as` to `AgentBlueprint`
    * Added `invocable_as` to `AgentBlueprintsCreateRequest`
    * Added `invocable_as` to `AgentBlueprintsUpdateRequest`
    * Added enum `AgentBlueprintInvocableAsInstanceTypes`
    * Added enum `AgentBlueprintsCreateRequestInvocableAsInstanceTypes`
    * Added enum `AgentBlueprintsUpdateRequestInvocableAsInstanceTypes`
  * **[audit_logs](https://workos.com/docs/reference/audit-logs)**:
    * Changed errors for endpoint `GET /audit_logs/actions`
    * Changed errors for endpoint `GET /audit_logs/actions/{actionName}/schemas`
    * Changed errors for endpoint `POST /audit_logs/actions/{actionName}/schemas`
    * Changed errors for endpoint `POST /audit_logs/events`
    * Changed errors for endpoint `POST /audit_logs/exports`
    * Changed errors for endpoint `GET /audit_logs/exports/{auditLogExportId}`
  * **[authorization](https://workos.com/docs/reference/fga)**:
    * Changed errors for endpoint `GET /authorization/organization_memberships/{organization_membership_id}/role_assignments`
    * Changed errors for endpoint `POST /authorization/groups/{group_id}/role_assignments`
    * Changed errors for endpoint `PUT /authorization/groups/{group_id}/role_assignments`
    * Changed errors for endpoint `GET /authorization/groups/{group_id}/role_assignments/{role_assignment_id}`
    * Changed errors for endpoint `POST /authorization/organization_memberships/{organization_membership_id}/check`
    * Changed errors for endpoint `GET /authorization/organization_memberships/{organization_membership_id}/resources`
    * Changed errors for endpoint `GET /authorization/organization_memberships/{organization_membership_id}/resources/{resource_id}/permissions`
    * Changed errors for endpoint `GET /authorization/organization_memberships/{organization_membership_id}/resources/{resource_type_slug}/{external_id}/permissions`
    * Changed errors for endpoint `POST /authorization/organization_memberships/{organization_membership_id}/role_assignments`
    * Changed errors for endpoint `GET /authorization/organizations/{organization_id}/resources/{resource_type_slug}/{external_id}`
    * Changed errors for endpoint `PATCH /authorization/organizations/{organization_id}/resources/{resource_type_slug}/{external_id}`
    * Changed errors for endpoint `GET /authorization/organizations/{organization_id}/resources/{resource_type_slug}/{external_id}/organization_memberships`
    * Changed errors for endpoint `GET /authorization/organizations/{organization_id}/resources/{resource_type_slug}/{external_id}/role_assignments`
    * Changed errors for endpoint `GET /authorization/resources`
    * Changed errors for endpoint `POST /authorization/resources`
    * Changed errors for endpoint `GET /authorization/resources/{resource_id}`
    * Changed errors for endpoint `PATCH /authorization/resources/{resource_id}`
    * Changed errors for endpoint `GET /authorization/resources/{resource_id}/organization_memberships`
    * Changed errors for endpoint `GET /authorization/resources/{resource_id}/role_assignments`
  * **[directory_sync](https://workos.com/docs/reference/directory-sync)**:
    * Added model `DirectorySyncResponse`
    * Added model `DirectorySyncRateLimitError`
    * Added endpoint `POST /directories/{id}/sync`
  * **[feature_flags](https://workos.com/docs/reference/feature-flags)**:
    * Changed errors for endpoint `PUT /feature-flags/{slug}/disable`
    * Changed errors for endpoint `PUT /feature-flags/{slug}/enable`
  * **[organization_membership](https://workos.com/docs/reference/authkit/organization-membership)**:
    * Changed errors for endpoint `DELETE /user_management/organization_memberships/{id}`
  * **[organizations](https://workos.com/docs/reference/organization)**:
    * Changed errors for endpoint `GET /organizations/{id}/audit_logs_retention`
    * Changed errors for endpoint `PUT /organizations/{id}/audit_logs_retention`
    * Changed errors for endpoint `POST /organizations/{organization_id}/it_contacts/{contact_id}/invite`
  * **[pipes](https://workos.com/docs/reference/pipes)**:
    * Added `established_by_user_id` to `ConnectedAccountWriteResponse`
    * Added `state_reason` to `ConnectedAccountWriteResponse`
    * Added `established_by_user_id` to `ConnectedAccount`
    * Added `state_reason` to `ConnectedAccount`
    * Added `established_by_user_id` to `DataIntegrationsListResponseDataConnectedAccount`
    * Added `state_reason` to `DataIntegrationsListResponseDataConnectedAccount`
    * Changed idempotency-key contract for endpoint `POST /data-integrations/{slug}/api-key`
    * Changed idempotency-key contract for endpoint `POST /data-integrations/{slug}/client-credentials`
    * Changed idempotency-key contract for endpoint `POST /organizations/{organization_id}/connected_accounts/{slug}`
    * Changed idempotency-key contract for endpoint `POST /user_management/users/{user_id}/connected_accounts/{slug}`
    * Added model `ConnectedAccountWriteResponse`
    * Added model `ConnectedAccountWriteResponseWarning`
    * Added `account_display_name` to `CreateOrganizationConnectedAccount`
    * Added `account_identifier` to `CreateOrganizationConnectedAccount`
    * Added `account_display_name` to `OrganizationConnectedAccount`
    * Added `account_identifier` to `OrganizationConnectedAccount`
    * Added `account_display_name` to `CreateConnectedAccount`
    * Added `account_identifier` to `CreateConnectedAccount`
    * Added `account_display_name` to `ConnectedAccountInput`
    * Added `account_identifier` to `ConnectedAccountInput`
    * Added `account_display_name` to `DataIntegrationsCreateApiKeyConnectionRequest`
    * Added `account_identifier` to `DataIntegrationsCreateApiKeyConnectionRequest`
    * Added `account_display_name` to `DataIntegrationsUpsertApiKeyRequest`
    * Added `account_identifier` to `DataIntegrationsUpsertApiKeyRequest`
    * Added `account_display_name` to `ReauthorizeDataIntegrationsUpsertApiKeyRequest`
    * Added `account_identifier` to `ReauthorizeDataIntegrationsUpsertApiKeyRequest`
    * Added `account_display_name` to `DataIntegrationsUpsertApiKeyRequest2`
    * Added `account_identifier` to `DataIntegrationsUpsertApiKeyRequest2`
    * Added `account_display_name` to `DataIntegrationsGetDataIntegrationAuthorizeUrlRequest`
    * Added `account_display_name` to `AddDataIntegrationsGetDataIntegrationAuthorizeUrlRequest`
    * Added `account_display_name` to `ReauthorizeDataIntegrationsGetDataIntegrationAuthorizeUrlRequest`
    * Added `account_display_name` to `DataIntegrationsCreateClientCredentialsConnectionRequest`
    * Added `account_identifier` to `DataIntegrationsCreateClientCredentialsConnectionRequest`
    * Added `account_display_name` to `DataIntegrationsUpsertClientCredentialsRequest`
    * Added `account_identifier` to `DataIntegrationsUpsertClientCredentialsRequest`
    * Added `account_display_name` to `ReauthorizeDataIntegrationsUpsertClientCredentialsRequest`
    * Added `account_identifier` to `ReauthorizeDataIntegrationsUpsertClientCredentialsRequest`
    * Added `account_display_name` to `DataIntegrationsUpsertClientCredentialsRequest2`
    * Added `account_identifier` to `DataIntegrationsUpsertClientCredentialsRequest2`
    * Added enum `ConnectedAccountWriteResponseConnectionRole`
    * Added enum `ConnectedAccountWriteResponseAuthMethod`
    * Added enum `ConnectedAccountWriteResponseState`
    * Changed errors for endpoint `POST /data-integrations/{slug}/api-key`
    * Changed errors for endpoint `POST /data-integrations/{slug}/authorize`
    * Changed errors for endpoint `POST /data-integrations/{slug}/client-credentials`
    * Added model `AddDataIntegrationsGetDataIntegrationAuthorizeUrlRequest`
    * Added model `ReauthorizeDataIntegrationsGetDataIntegrationAuthorizeUrlRequest`
    * Added enum `AddDataIntegrationsGetDataIntegrationAuthorizeUrlRequestConnectionOwner`
    * Added enum `ReauthorizeDataIntegrationsGetDataIntegrationAuthorizeUrlRequestConnectionOwner`
    * Added model `DataIntegrationsCreateApiKeyConnectionRequest`
    * Added model `DataIntegrationsCreateClientCredentialsConnectionRequest`
    * Added enum `DataIntegrationsCreateApiKeyConnectionRequestConnectionOwner`
    * Added enum `DataIntegrationsCreateClientCredentialsConnectionRequestConnectionOwner`
    * Added endpoint `POST /data-integrations/{slug}/api-key`
    * Added endpoint `POST /data-integrations/{slug}/client-credentials`
    * Added `config` to `DataIntegrationVendedCredential`
    * Added model `DataIntegrationVendedCredential`
    * Added model `CreateOrganizationConnectedAccount`
    * Added model `CreateConnectedAccount`
    * Added model `AddDataIntegrationsUpsertApiKeyRequest`
    * Added model `ReauthorizeDataIntegrationsUpsertApiKeyRequest`
    * Added model `DataIntegrationsUpsertApiKeyRequest2`
    * Added model `AddDataIntegrationsUpsertClientCredentialsRequest`
    * Added model `ReauthorizeDataIntegrationsUpsertClientCredentialsRequest`
    * Added model `DataIntegrationsUpsertClientCredentialsRequest2`
    * Added enum `CreateOrganizationConnectedAccountState`
    * Added enum `CreateConnectedAccountState`
    * Added enum `AddDataIntegrationsUpsertApiKeyRequestConnectionOwner`
    * Added enum `ReauthorizeDataIntegrationsUpsertApiKeyRequestConnectionOwner`
    * Added enum `DataIntegrationsUpsertApiKeyRequest2ConnectionOwner`
    * Added enum `AddDataIntegrationsUpsertClientCredentialsRequestConnectionOwner`
    * Added enum `ReauthorizeDataIntegrationsUpsertClientCredentialsRequestConnectionOwner`
    * Added enum `DataIntegrationsUpsertClientCredentialsRequest2ConnectionOwner`
    * Added parameter `OrganizationsDataProviders.updateOrganizationDataInstallation.connection_intent`
    * Added parameter `UserManagementDataProviders.updateUserDataInstallation.connection_intent`
    * Added model `OrganizationConnectedAccount`
    * Added enum `OrganizationConnectedAccountState`
  * **[radar](https://workos.com/docs/reference/radar)**:
    * Changed errors for endpoint `POST /radar/attempts`
    * Changed errors for endpoint `PUT /radar/attempts/{id}`
    * Changed errors for endpoint `POST /radar/lists/{type}/{action}`
  * **[sso](https://workos.com/docs/reference/sso)**:
    * Added `code_verifier` to `TokenQuery`
  * **[user_management](https://workos.com/docs/reference/authkit/user)**:
    * Changed errors for endpoint `POST /user_management/invitations`
    * Changed errors for endpoint `POST /user_management/invitations/{id}/resend`
    * Changed errors for endpoint `POST /user_management/waitlist_entries/{id}/approve`
    * Changed errors for endpoint `PUT /user_management/users/{id}`

  **Fixes**
  * **[agents](https://workos.com/docs/reference/agents)**:
    * Changed errors for endpoint `POST /agents/blueprints/{agent_blueprint_id}/tokens`
  * **[pipes](https://workos.com/docs/reference/pipes)**:
    * Changed response of `Pipes.createApiKeyConnection` from `ConnectedAccount` to `ConnectedAccountWriteResponse`
    * Changed response of `Pipes.upsertApiKey` from `ConnectedAccount` to `ConnectedAccountWriteResponse`
    * Changed response of `Pipes.createClientCredentialsConnection` from `ConnectedAccount` to `ConnectedAccountWriteResponse`
    * Changed response of `Pipes.upsertClientCredentials` from `ConnectedAccount` to `ConnectedAccountWriteResponse`
    * Changed response of `OrganizationsDataProviders.createOrganizationDataInstallation` from `ConnectedAccount` to `ConnectedAccountWriteResponse`
    * Changed response of `OrganizationsDataProviders.updateOrganizationDataInstallation` from `ConnectedAccount` to `ConnectedAccountWriteResponse`
    * Changed response of `UserManagementDataProviders.createUserDataInstallation` from `ConnectedAccount` to `ConnectedAccountWriteResponse`
    * Changed response of `UserManagementDataProviders.updateUserDataInstallation` from `ConnectedAccount` to `ConnectedAccountWriteResponse`
    * Changed errors for endpoint `POST /organizations/{organization_id}/connected_accounts/{slug}`
    * Changed errors for endpoint `POST /user_management/users/{user_id}/connected_accounts/{slug}`
    * Changed errors for endpoint `PUT /data-integrations/{slug}/api-key`
    * Changed request body for `Pipes.getDataIntegrationAuthorizeUrl`
    * Changed errors for endpoint `POST /data-integrations/{slug}/authorize`
    * Changed errors for endpoint `PUT /data-integrations/{slug}/client-credentials`
    * Changed request body for `Pipes.upsertApiKey`
    * Changed request body for `Pipes.upsertClientCredentials`
    * Changed the type of `DataIntegrationCredentialsResponse.credential`
    * Removed `connected_account_id` from `DataIntegrationsUpsertApiKeyRequest`
    * Removed `connected_account_id` from `DataIntegrationsUpsertClientCredentialsRequest`
    * Changed request body of `OrganizationsDataProviders.createOrganizationDataInstallation` from `OrganizationConnectedAccount` to `CreateOrganizationConnectedAccount`
    * Changed request body of `UserManagementDataProviders.createUserDataInstallation` from `ConnectedAccountInput` to `CreateConnectedAccount`
    * Changed request body of `OrganizationsDataProviders.createOrganizationDataInstallation` from `ConnectedAccountInput` to `OrganizationConnectedAccount`
    * Changed request body of `OrganizationsDataProviders.updateOrganizationDataInstallation` from `ConnectedAccountInput` to `OrganizationConnectedAccount`
    * Changed errors for endpoint `PUT /organizations/{organization_id}/connected_accounts/{slug}`
  * **[sso](https://workos.com/docs/reference/sso)**:
    * Changed errors for endpoint `POST /connections`
    * Changed errors for endpoint `POST /connections/{connectionId}/saml_sp_signing_cert`

* [#323](https://github.com/workos/workos-dotnet/pull/323) feat(generated): regenerate from spec (2 changes)

  **Features**
  * **[user_management](https://workos.com/docs/reference/authkit/user)**:
    * Changed errors for endpoint `POST /user_management/users`
    * Changed errors for endpoint `POST /user_management/magic_auth`

  **Fixes**
  * **[user_management](https://workos.com/docs/reference/authkit/user)**:
    * Changed errors for endpoint `POST /user_management/authenticate`

## [6.4.0](https://github.com/workos/workos-dotnet/compare/v6.3.0...v6.4.0) (2026-09-18)

### Bug Fixes

* **client:** Reject dot-segment request paths ([#307](https://github.com/workos/workos-dotnet/issues/307)) ([879dd10](https://github.com/workos/workos-dotnet/commit/879dd100a923bcc2125eaa4218d67d96a791ea0b))
* **session:** Clarify opt-in JWT claim validation ([#306](https://github.com/workos/workos-dotnet/issues/306)) ([e7acc32](https://github.com/workos/workos-dotnet/commit/e7acc326167d75cecef1764fde82756b516c416b))

* [#304](https://github.com/workos/workos-dotnet/pull/304) fix(generated): regenerate from spec

  **Features**
  * **[pipes](https://workos.com/docs/reference/pipes)**:
    * Added `connected_account_id` to `DataIntegrationsVendCredentialsRequest`
    * Added `connected_account_id` to `DataIntegrationsGetUserTokenRequest`
    * Added parameter `UserManagementDataProviders.getUserDataInstallation.connected_account_id`
    * Changed errors for endpoint `GET /user_management/users/{user_id}/connected_accounts/{slug}`
    * Added parameter `UserManagementDataProviders.updateUserDataInstallation.connected_account_id`
    * Changed errors for endpoint `PUT /user_management/users/{user_id}/connected_accounts/{slug}`
    * Added parameter `UserManagementDataProviders.deleteUserDataInstallation.connected_account_id`
    * Changed errors for endpoint `DELETE /user_management/users/{user_id}/connected_accounts/{slug}`
    * Added `connected_accounts` to `DataIntegrationsListResponseData`
    * Changed errors for endpoint `PUT /data-integrations/{slug}`
    * Changed errors for endpoint `PUT /data-integrations/{slug}/api-key`
    * Changed errors for endpoint `PUT /data-integrations/{slug}/client-credentials`
    * Changed errors for endpoint `POST /data-integrations/{slug}/credentials`
    * Changed errors for endpoint `POST /data-integrations/{provider}/token`

* [#308](https://github.com/workos/workos-dotnet/pull/308) feat(generated): regenerate from spec (4 changes)

  **Features**
  * **[admin_portal](https://workos.com/docs/reference/admin-portal)**:
    * Changed the format of `PortalLinkResponse.link`
  * **[agents](https://workos.com/docs/reference/agents)**:
    * Added parameter `AgentsSessions.list.organization_id`
    * Changed the format of `ClaimViewResponse.user_code`
    * Changed the format of `AgentAdminValidateCredentialRequest.credential`
  * **[api_keys](https://workos.com/docs/reference/authkit/api-keys)**:
    * Changed the format of `ValidateApiKey.value`
    * Changed the format of `OrganizationApiKeyWithValue.value`
    * Changed the format of `UserApiKeyWithValue.value`
  * **[multi_factor_auth](https://workos.com/docs/reference/authkit/mfa)**:
    * Changed the format of `AuthenticationChallenge.code`
    * Changed the format of `AuthenticationFactorEnrolledTotp.secret`
    * Changed the format of `AuthenticationFactorEnrolledTotp.qr_code`
    * Changed the format of `AuthenticationFactorEnrolledTotp.uri`
    * Changed the format of `AuthenticationChallengesVerifyRequest.code`
  * **[pipes](https://workos.com/docs/reference/pipes)**:
    * Added `supports_multiple_connections` to `DataIntegrationsVendCredentialsRequest`
    * Added `supports_multiple_connections` to `DataIntegrationsGetUserTokenRequest`
    * Added parameter `UserManagementDataProviders.getUserDataInstallation.supports_multiple_connections`
    * Added parameter `UserManagementDataProviders.updateUserDataInstallation.supports_multiple_connections`
    * Added parameter `UserManagementDataProviders.deleteUserDataInstallation.supports_multiple_connections`
    * Added parameter `UserManagementDataProviders.getUserDataIntegrations.supports_multiple_connections`
    * Added enum `PipesOwnership`
    * Added `user` to `CreateDataIntegrationOwnership`
    * Added `user` to `DataIntegrationOwnership`
    * Added endpoint `GET /data-integrations/{slug}/organization`
    * Added endpoint `PUT /data-integrations/{slug}/organization`
    * Added endpoint `DELETE /data-integrations/{slug}/organization`
    * Added parameter `Pipes.listDataIntegrations.ownership`
    * Changed errors for endpoint `GET /data-integrations`
    * Changed errors for endpoint `PUT /user_management/users/{user_id}/connected_accounts/{slug}`
    * Changed errors for endpoint `DELETE /user_management/users/{user_id}/connected_accounts/{slug}`
    * Changed the format of `DataIntegrationCredentialsResponseCredential.value`
    * Added `connection_owner` to `DataIntegrationsUpsertApiKeyRequest`
    * Added `connection_owner` to `DataIntegrationsUpsertClientCredentialsRequest`
    * Added enum `DataIntegrationsUpsertApiKeyRequestConnectionOwner`
    * Added enum `DataIntegrationsUpsertClientCredentialsRequestConnectionOwner`
    * Added model `AccountSelectionRequiredError`
    * Added `connected_account_id` to `DataIntegrationsUpsertApiKeyRequest`
    * Added `connected_account_id` to `DataIntegrationsUpsertClientCredentialsRequest`
    * Added `ownership` to `CreateDataIntegration`
    * Added `ownership` to `DataIntegration`
    * Added `connection_owner` to `DataIntegrationsVendCredentialsRequest`
    * Added `connection_owner` to `DataIntegrationsGetUserTokenRequest`
    * Added enum `CreateDataIntegrationOwnership`
    * Added enum `DataIntegrationOwnership`
    * Added enum `DataIntegrationsVendCredentialsRequestConnectionOwner`
    * Added enum `DataIntegrationsGetUserTokenRequestConnectionOwner`
    * Changed errors for endpoint `POST /data-integrations/{slug}/credentials`
    * Changed errors for endpoint `POST /data-integrations/{provider}/token`
  * **[sso](https://workos.com/docs/reference/sso)**:
    * Changed the format of `CreateConnectionKeyPair.key`
    * Changed the format of `TokenQuery.code`
    * Changed the format of `SSOLogoutAuthorizeResponse.logout_url`
  * **[user_management](https://workos.com/docs/reference/authkit/user)**:
    * Added model `CreateAuthkitOAuthResource`
    * Added model `AuthkitOAuthResource`
    * Added service `UserManagementAuthkitOAuthResources`
    * Changed the format of `DeviceAuthorizationResponse.verification_uri_complete`
    * Changed the format of `VerifyEmailAddress.code`
    * Changed the format of `ConfirmEmailChange.code`
    * Changed the format of `MagicAuth.code`
    * Changed the format of `UserInvite.accept_invitation_url`
    * Changed the format of `EmailVerification.code`
    * Changed the format of `PasswordReset.password_reset_url`
    * Changed the format of `AuthenticateResponse.authkit_authorization_code`
    * Changed the format of `DeviceAuthorizationResponse.device_code`
    * Changed the format of `DeviceAuthorizationResponse.user_code`
    * Changed the format of `AuthorizationCodeSessionAuthenticateRequest.code`
    * Changed the format of `AuthorizationCodeSessionAuthenticateRequest.code_verifier`
    * Changed the format of `MagicAuthCodeSessionAuthenticateRequest.code`
    * Changed the format of `EmailVerificationCodeSessionAuthenticateRequest.code`
    * Changed the format of `MfaTotpSessionAuthenticateRequest.code`
    * Changed the format of `RadarEmailChallengeCodeSessionAuthenticateRequest.code`
    * Changed the format of `RadarSmsChallengeCodeSessionAuthenticateRequest.code`
    * Changed the format of `DeviceCodeSessionAuthenticateRequest.device_code`
    * Changed the format of `Invitation.accept_invitation_url`
    * Changed the format of `MagicAuthSendMagicAuthCodeAndReturnResponse.code`
  * **[radar](https://workos.com/docs/reference/radar)**:
    * Changed the format of `RadarChallenge.code`
  * **[vault](https://workos.com/docs/reference/vault)**:
    * Changed the format of `CreateObjectRequest.value`
    * Changed the format of `VaultObject.value`
    * Changed the format of `UpdateObjectRequest.value`

  **Fixes**
  * **[pipes](https://workos.com/docs/reference/pipes)**:
    * Removed `userland_user` from `CreateDataIntegrationOwnership`
    * Removed `userland_user` from `DataIntegrationOwnership`
    * Changed errors for endpoint `POST /user_management/users/{user_id}/connected_accounts/{slug}`
    * Changed errors for endpoint `PUT /data-integrations/{slug}/api-key`
    * Changed errors for endpoint `PUT /data-integrations/{slug}/client-credentials`
    * Changed errors for endpoint `POST /data-integrations/{slug}/credentials`
    * Changed errors for endpoint `POST /data-integrations/{provider}/token`
    * Changed errors for endpoint `GET /user_management/users/{user_id}/connected_accounts/{slug}`
    * Changed errors for endpoint `PUT /user_management/users/{user_id}/connected_accounts/{slug}`
    * Changed errors for endpoint `DELETE /user_management/users/{user_id}/connected_accounts/{slug}`
    * Changed the type of `DataIntegrationInstallation.user_id`

* [#311](https://github.com/workos/workos-dotnet/pull/311) fix(generated): regenerate from spec (1 change)

  **Features**
  * **[multi_factor_auth](https://workos.com/docs/reference/authkit/mfa)**:
    * Changed errors for endpoint `POST /auth/factors/{id}/challenge`
  * **[pipes](https://workos.com/docs/reference/pipes)**:
    * Added `connection_owner` to `DataIntegrationsListResponseData`
    * Added enum `DataIntegrationsListResponseDataConnectionOwner`
    * Added `connection_role` to `DataIntegrationsListResponseDataConnectedAccount`
    * Added `account_identifier` to `DataIntegrationsListResponseDataConnectedAccount`
    * Added `account_display_name` to `DataIntegrationsListResponseDataConnectedAccount`
    * Added enum `DataIntegrationsListResponseDataConnectedAccountConnectionRole`
    * Added `connection_role` to `DataIntegrationInstallation`
    * Added `account_identifier` to `DataIntegrationInstallation`
    * Added `account_display_name` to `DataIntegrationInstallation`
    * Added enum `DataIntegrationInstallationConnectionRole`
    * Added `connection_owner` to `DataIntegrationsGetDataIntegrationAuthorizeUrlRequest`
    * Added enum `DataIntegrationsGetDataIntegrationAuthorizeUrlRequestConnectionOwner`
    * Added the organization connected-account operations on `Pipes`: `client.Pipes.GetOrganizationConnectedAccountAsync`, `CreateOrganizationConnectedAccountAsync`, `UpdateOrganizationConnectedAccountAsync`, `DeleteOrganizationConnectedAccountAsync`, `ListOrganizationDataProvidersAsync`
  * **[connect](https://workos.com/docs/reference/workos-connect/standalone)**:
    * Added `connection_role` to `ConnectedAccount`
    * Added `account_identifier` to `ConnectedAccount`
    * Added `account_display_name` to `ConnectedAccount`
    * Added enum `ConnectedAccountConnectionRole`
  * **[webhooks](https://workos.com/docs/reference/webhooks)**:
    * Added `pipes.account_connection.add_failed` to `CreateWebhookEndpointEvents`
    * Added `pipes.account_connection.connected` to `CreateWebhookEndpointEvents`
    * Added `pipes.account_connection.connection_failed` to `CreateWebhookEndpointEvents`
    * Added `pipes.account_connection.disconnected` to `CreateWebhookEndpointEvents`
    * Added `pipes.account_connection.reauthorization_needed` to `CreateWebhookEndpointEvents`
    * Added `pipes.account_connection.add_failed` to `UpdateWebhookEndpointEvents`
    * Added `pipes.account_connection.connected` to `UpdateWebhookEndpointEvents`
    * Added `pipes.account_connection.connection_failed` to `UpdateWebhookEndpointEvents`
    * Added `pipes.account_connection.disconnected` to `UpdateWebhookEndpointEvents`
    * Added `pipes.account_connection.reauthorization_needed` to `UpdateWebhookEndpointEvents`

  **Fixes**
  * **[multi_factor_auth](https://workos.com/docs/reference/authkit/mfa)**:
    * Changed errors for endpoint `POST /auth/factors/{id}/challenge`

* [#313](https://github.com/workos/workos-dotnet/pull/313) fix(generated): regenerate from spec (3 changes)

  **Fixes**
  * **[pipes](https://workos.com/docs/reference/pipes)**:
    * Removed unused types left behind by earlier renames: `PipesConnectedAccountConnectionFailedData`, `CreateDataIntegrationAuthMethods`
  * **[user_management](https://workos.com/docs/reference/authkit/user)**:
    * Removed unused enums left behind by earlier renames: `WaitlistUserState`, `SessionCreatedDataStatus`
  * **[multi_factor_auth](https://workos.com/docs/reference/authkit/mfa)**:
    * Changed errors for endpoint `POST /auth/factors/{id}/challenge`

## [6.3.0](https://github.com/workos/workos-dotnet/compare/v6.2.0...v6.3.0) (2026-09-01)

* [#300](https://github.com/workos/workos-dotnet/pull/300) feat(generated): regenerate from spec (2 changes)

  **⚠️ Breaking**
  * **[agents](https://workos.com/docs/reference/agents)**:
    * Removed service `Agents`
  * **[sso](https://workos.com/docs/reference/sso)**:
    * Removed model `TokenBody`
    * Removed enum `TokenBodyGrantType`
    * Removed model `TokenQuery`
    * Changed parameter `SSO.token.grant_type`

  **Features**
  * **[agents](https://workos.com/docs/reference/agents)**:
    * Added model `AgentBlueprint`
    * Added model `AgentInstance`
    * Added model `AgentToken`
    * Added model `AgentInstanceSession`
    * Added model `AgentBlueprintInvocableBy`
    * Added model `AgentBlueprintSessionSetting`
    * Added model `AgentBlueprintsCreateRequest`
    * Added model `AgentBlueprintsCreateRequestInvocableBy`
    * Added model `AgentBlueprintsCreateRequestSessionSetting`
    * Added model `AgentBlueprintsUpdateRequest`
    * Added model `AgentBlueprintsUpdateRequestInvocableBy`
    * Added model `AgentBlueprintsUpdateRequestSessionSetting`
    * Added model `AgentBlueprintsTokenMintTokenRequest`
    * Added enum `AgentInstanceType`
    * Added enum `AgentInstanceSessionStatus`
    * Added enum `AgentBlueprintsTokenMintTokenRequestType`
  * **agents_blueprints**:
    * Added service `AgentsBlueprints`
  * **agents_blueprints_tokens**:
    * Added service `AgentsBlueprintsTokens`
  * **agents_instances**:
    * Added service `AgentsInstances`
  * **agents_registrations**:
    * Added service `AgentsRegistrations`
  * **agents_sessions**:
    * Added service `AgentsSessions`
  * **[organizations](https://workos.com/docs/reference/organization)**:
    * Added `retention_period` to `UpdateAuditLogsRetention`
    * Made `UpdateAuditLogsRetention.retention_period_in_days` optional
    * Added enum `UpdateAuditLogsRetentionRetentionPeriod`
    * Added model `CreateItContact`
    * Added model `InviteItContact`
    * Added model `ItContact`
    * Added model `ItContactList`
    * Added model `ItContactListListMetadata`
    * Added enum `InviteItContactIntents`
    * Added service `OrganizationsItContacts`
  * **platform_teams**:
    * Added model `CreateTeam`
    * Added model `Team`
    * Added enum `TeamProductionState`
    * Added service `PlatformTeams`
  * **[sso](https://workos.com/docs/reference/sso)**:
    * Added model `TokenQuery`
    * Added enum `TokenQueryGrantType`
    * Added model `CreateConnectionKeyPair`
    * Added model `CreateConnectionSAMLOptions`
    * Added model `CreateConnectionOidcOptions`
    * Added model `CreateConnectionStandardAttributes`
    * Added model `CreateConnectionAttributeMaps`
    * Added model `CreateConnection`
    * Added model `PatchConnectionSAMLOptions`
    * Added model `PatchConnectionOidcOptions`
    * Added model `PatchConnectionStandardAttributes`
    * Added model `PatchConnectionAttributeMaps`
    * Added model `PatchConnection`
    * Added model `CreateSAMLIdpSigningCertificate`
    * Added model `SAMLIdpSigningCertificate`
    * Added model `SAMLIdpSigningCertificateList`
    * Added model `SAMLSpEncryptionCertificate`
    * Added model `SAMLSpEncryptionCertificateList`
    * Added model `SAMLSpSigningCertificate`
    * Added enum `CreateConnectionOidcOptionsIdTokenSignatureAlgorithm`
    * Added enum `PatchConnectionOidcOptionsIdTokenSignatureAlgorithm`
    * Added endpoint `POST /connections`
    * Added endpoint `GET /connections/{connectionId}/saml_idp_signing_certs`
    * Added endpoint `POST /connections/{connectionId}/saml_idp_signing_certs`
    * Added endpoint `DELETE /connections/{connectionId}/saml_idp_signing_certs/{certificateId}`
    * Added endpoint `GET /connections/{connectionId}/saml_sp_encryption_certs`
    * Added endpoint `POST /connections/{connectionId}/saml_sp_encryption_certs`
    * Added endpoint `DELETE /connections/{connectionId}/saml_sp_encryption_certs/{certificateId}`
    * Added endpoint `GET /connections/{connectionId}/saml_sp_signing_cert`
    * Added endpoint `POST /connections/{connectionId}/saml_sp_signing_cert`
    * Added endpoint `DELETE /connections/{connectionId}/saml_sp_signing_cert/{certificateId}`
    * Added endpoint `PATCH /connections/{id}`
    * Added model `TokenBody`
    * Added enum `TokenBodyGrantType`
    * Added enum `SSOGrantType`
    * Changed required status for parameter `SSO.token.code`
  * **[user_management](https://workos.com/docs/reference/authkit/user)**:
    * Added enum `CreateConnectionOidcOptionsTokenAuthenticationMethod`
    * Added enum `PatchConnectionOidcOptionsTokenAuthenticationMethod`
    * Added model `EmailCompletionSessionAuthenticateRequest`
    * Added model `CreateWaitlistEntry`
    * Added model `Waitlist`
    * Added model `WaitlistEntry`
    * Added enum `WaitlistEntryState`
    * Added enum `UserManagementWaitlistsState`
    * Added service `UserManagementWaitlists`
  * **[webhooks](https://workos.com/docs/reference/webhooks)**:
    * Added `agent.instance.created` to `CreateWebhookEndpointEvents`
    * Added `agent.instance.deleted` to `CreateWebhookEndpointEvents`
    * Added `agent.instance.session.created` to `CreateWebhookEndpointEvents`
    * Added `agent.instance.session.revoked` to `CreateWebhookEndpointEvents`
    * Added `agent.instance.created` to `UpdateWebhookEndpointEvents`
    * Added `agent.instance.deleted` to `UpdateWebhookEndpointEvents`
    * Added `agent.instance.session.created` to `UpdateWebhookEndpointEvents`
    * Added `agent.instance.session.revoked` to `UpdateWebhookEndpointEvents`
    * Added `agent.blueprint.created` to `CreateWebhookEndpointEvents`
    * Added `agent.blueprint.deleted` to `CreateWebhookEndpointEvents`
    * Added `agent.blueprint.updated` to `CreateWebhookEndpointEvents`
    * Added `agent.blueprint.created` to `UpdateWebhookEndpointEvents`
    * Added `agent.blueprint.deleted` to `UpdateWebhookEndpointEvents`
    * Added `agent.blueprint.updated` to `UpdateWebhookEndpointEvents`

  **Fixes**
  * **[sso](https://workos.com/docs/reference/sso)**:
    * Changed request body of `SSO.token` from `TokenBody` to `TokenQuery`
    * Removed `DiscordOAuth` from `ConnectionType`
    * Removed `GrokOAuth` from `ConnectionType`
    * Removed `XOAuth` from `ConnectionType`
    * Removed `DiscordOAuth` from `ProfileConnectionType`
    * Removed `GrokOAuth` from `ProfileConnectionType`
    * Removed `XOAuth` from `ProfileConnectionType`
    * Removed `DiscordOAuth` from `ConnectionsConnectionType`
    * Removed `GrokOAuth` from `ConnectionsConnectionType`
    * Removed `XOAuth` from `ConnectionsConnectionType`
    * Changed request body of `SSO.token` from `TokenQuery` to `TokenBody`
  * **[user_management](https://workos.com/docs/reference/authkit/user)**:
    * Changed request body for `UserManagementAuthentication.authenticate`
    * Changed errors for endpoint `POST /user_management/authenticate`
    * Removed `DiscordOAuth` from `AuthenticateResponseAuthenticationMethod`
    * Removed `GrokOAuth` from `AuthenticateResponseAuthenticationMethod`
    * Removed `XOAuth` from `AuthenticateResponseAuthenticationMethod`
    * Removed `DiscordOAuth` from `UserIdentitiesGetItemProvider`
    * Removed `GrokOAuth` from `UserIdentitiesGetItemProvider`
    * Removed `XOAuth` from `UserIdentitiesGetItemProvider`
    * Changed errors for endpoint `DELETE /user_management/users/{id}`

* [#303](https://github.com/workos/workos-dotnet/pull/303) fix(generated): regenerate from spec

  **Features**
  * **[agents](https://workos.com/docs/reference/agents)**:
    * Made `AgentBlueprintsCreateRequest.session_settings` optional
    * Added model `AgentTokenValidation`
    * Added model `AgentBlueprintsTokenValidateTokenRequest`
  * **agents_blueprints_tokens**:
    * Added endpoint `POST /agents/blueprints/{agent_blueprint_id}/tokens/validate`

## [6.2.0](https://github.com/workos/workos-dotnet/compare/v6.1.0...v6.2.0) (2026-08-11)

* [#293](https://github.com/workos/workos-dotnet/pull/293) feat(generated)!: regenerate from spec (1 change)

  **⚠️ Breaking**
  * **[events](https://workos.com/docs/reference/events)**:
    * Changed required status for parameter `Events.list.events`

  **Features**
  * **[groups](https://workos.com/docs/reference/groups)**:
    * Added parameter `Groups.list.search`
  * **[connect](https://workos.com/docs/reference/workos-connect/standalone)**:
    * Added `client_id` to `ConnectedAccount`
    * Added `client_secret_last_4` to `ConnectedAccount`
    * Added `config` to `ConnectedAccount`
  * **[pipes](https://workos.com/docs/reference/pipes)**:
    * Added `client_id` to `DataIntegrationsListResponseDataConnectedAccount`
    * Added `client_secret_last_4` to `DataIntegrationsListResponseDataConnectedAccount`
    * Added `config` to `DataIntegrationsListResponseDataConnectedAccount`
    * Changed errors for endpoint `POST /data-integrations/{slug}/credentials`
    * Made `CustomProviderDefinition.authorization_url` optional
    * Made `CustomProviderDefinition.token_url` optional
    * Added model `DataIntegrationsUpsertClientCredentialsRequest`
    * Added `client_credentials` to `CreateDataIntegrationAuthMethods`
    * Added endpoint `PUT /data-integrations/{slug}/client-credentials`
  * **[sso](https://workos.com/docs/reference/sso)**:
    * Added `XOAuth` to `ConnectionType`
    * Added `XOAuth` to `ProfileConnectionType`
    * Added `XOAuth` to `ConnectionsConnectionType`
    * Added `GrokOAuth` to `ConnectionType`
    * Added `GrokOAuth` to `ProfileConnectionType`
    * Added `GrokOAuth` to `ConnectionsConnectionType`
  * **[user_management](https://workos.com/docs/reference/authkit/user)**:
    * Changed errors for endpoint `DELETE /user_management/users/{id}`
    * Added `password_salt_position` to `CreateUser`
    * Added `password_salt_position` to `UpdateUser`
    * Made `RadarSmsChallengeCodeSessionAuthenticateRequest.verification_id` optional
    * Made `RadarSmsChallengeCodeSessionAuthenticateRequest.phone_number` optional
    * Added enum `CreateUserPasswordSaltPosition`
    * Added enum `UpdateUserPasswordSaltPosition`
    * Added `XOAuth` to `AuthenticateResponseAuthenticationMethod`
    * Added `XOAuth` to `UserIdentitiesGetItemProvider`
    * Added `GrokOAuth` to `AuthenticateResponseAuthenticationMethod`
    * Added `GrokOAuth` to `UserIdentitiesGetItemProvider`
  * **[webhooks](https://workos.com/docs/reference/webhooks)**:
    * Added `agent.registration.refreshed` to `CreateWebhookEndpointEvents`
    * Added `agent.registration.refreshed` to `UpdateWebhookEndpointEvents`

  **Fixes**
  * **[pipes](https://workos.com/docs/reference/pipes)**:
    * Changed the type of `DataIntegration.credentials`
  * **[user_management](https://workos.com/docs/reference/authkit/user)**:
    * Changed errors for endpoint `POST /user_management/authenticate`
    * Changed errors for endpoint `POST /user_management/users`
    * Changed errors for endpoint `PUT /user_management/users/{id}`

## [6.1.0](https://github.com/workos/workos-dotnet/compare/v6.0.0...v6.1.0) (2026-07-28)

* [#290](https://github.com/workos/workos-dotnet/pull/290) fix(generated): regenerate from spec

  **Features**
  * **[pipes](https://workos.com/docs/reference/pipes)**:
    * Added `config` to `DataIntegrationsGetDataIntegrationAuthorizeUrlRequest`
    * Added `client_credentials` to `DataIntegrationAuthMethods`
    * Added `client_credentials` to `DataIntegrationsListResponseDataAuthMethods`
    * Added `client_credentials` to `DataIntegrationsListResponseDataConnectedAccountAuthMethod`
    * Added `config` to Pipes models
  * **[connect](https://workos.com/docs/reference/workos-connect/standalone)**:
    * Added `client_credentials` to `ConnectedAccountAuthMethod`

  **Fixes**
  * **[user_management](https://workos.com/docs/reference/authkit/user)**:
    * Changed errors for endpoint `POST /user_management/invitations`
    * Changed errors for endpoint `POST /user_management/invitations/{id}/resend`
    * Changed errors for endpoint `POST /user_management/magic_auth`
    * Changed errors for endpoint `POST /user_management/authenticate`

* [#292](https://github.com/workos/workos-dotnet/pull/292) fix(generated): regenerate from spec

  **Fixes**
  * **[sso](https://workos.com/docs/reference/sso)**:
    * Removed `callback_endpoint` from `Connection`

## [6.0.0](https://github.com/workos/workos-dotnet/compare/v5.5.0...v6.0.0) (2026-07-22)

* [#285](https://github.com/workos/workos-dotnet/pull/285) fix(generated): regenerate from spec

  **Features**
  * **[audit_logs](https://workos.com/docs/reference/audit-logs)**:
    * Added `expired` to `AuditLogExportState`

* [#288](https://github.com/workos/workos-dotnet/pull/288) feat(generated)!: regenerate from spec (1 change)

  **Features**
  * **agents**:
    * Added model `ClaimViewResponse`
    * Added model `ClaimViewResponseOrganization`
    * Added model `AgentAdminLinkClaimAttemptToExternalUserRequest`
    * Added model `AgentAdminLinkClaimAttemptToExternalUserRequestUser`
    * Added enum `ClaimViewResponseStatus`
    * Added endpoint `PATCH /agents/claims/attempts`
    * Added model `AgentRegistration`
    * Added model `AgentCredentialValidation`
    * Added model `AgentRegistrationAgentIdentity`
    * Added model `AgentRegistrationClaim`
    * Added model `AgentAdminValidateCredentialRequest`
    * Added model `AgentRegistrationClaimClaimCompletion`
    * Added enum `AgentRegistrationStatus`
    * Added enum `AgentRegistrationKind`
    * Added enum `AgentAdminValidateCredentialRequestType`
    * Added service `Agents`
  * **[api_keys](https://workos.com/docs/reference/authkit/api-keys)**:
    * Added `agent_registration_id` to `ApiKeyValidationResponse`
  * **[connect](https://workos.com/docs/reference/workos-connect/standalone)**:
    * Added enum `ApplicationsRegistrationTypes`
    * Added parameter `Applications.list.registration_types`
  * **[directory_sync](https://workos.com/docs/reference/directory-sync)**:
    * Added parameter `DirectoryUsers.list.idp_id`
    * Added parameter `DirectoryUsers.list.email`
  * **[organizations](https://workos.com/docs/reference/organization)**:
    * Added model `OrganizationAuthorizedConnectApplicationList`
    * Added model `OrganizationAuthorizedConnectApplicationListData`
    * Added model `OrganizationAuthorizedConnectApplicationListListMetadata`
    * Added service `OrganizationsAuthorizedApplications`
  * **[pipes](https://workos.com/docs/reference/pipes)**:
    * Added model `DataIntegrationInstallation`
    * Added `auth_methods` to `CreateDataIntegration`
    * Added `api_key` to `CreateDataIntegration`
    * Added `api_key` to `UpdateDataIntegration`
    * Added `auth_methods` to `DataIntegration`
    * Added `installation` to `DataIntegration`
    * Added enum `CreateDataIntegrationAuthMethods`
    * Added enum `DataIntegrationAuthMethods`
    * Added model `DataIntegrationCredentialsResponse`
    * Added model `DataIntegrationCredentialsResponseCredential`
    * Added model `DataIntegrationsUpsertApiKeyRequest`
    * Added model `DataIntegrationsVendCredentialsRequest`
    * Added enum `DataIntegrationCredentialsResponseError`
    * Added endpoint `PUT /data-integrations/{slug}/api-key`
    * Added endpoint `POST /data-integrations/{slug}/credentials`
  * **[sso](https://workos.com/docs/reference/sso)**:
    * Added parameter `SSO.authorize.prompt`
  * **[user_management](https://workos.com/docs/reference/authkit/user)**:
    * Added `ssha256` to `CreateUserPasswordHashType`
    * Added `ssha256` to `UpdateUserPasswordHashType`
    * Added endpoint `GET /user_management/radar_challenges/{id}`
  * **[webhooks](https://workos.com/docs/reference/webhooks)**:
    * Added `agent.registration.revoked` to `CreateWebhookEndpointEvents`
    * Added `agent.registration.revoked` to `UpdateWebhookEndpointEvents`
    * Added `agent.registration.deleted` to `CreateWebhookEndpointEvents`
    * Added `agent.registration.deleted` to `UpdateWebhookEndpointEvents`
    * Added `radar.challenge_created` to `CreateWebhookEndpointEvents`
    * Added `radar.challenge_created` to `UpdateWebhookEndpointEvents`
    * Added `agent.registration.expired` to `CreateWebhookEndpointEvents`
    * Added `agent.registration.expired` to `UpdateWebhookEndpointEvents`
  * **[widgets](https://workos.com/docs/reference/widgets)**:
    * Made `WidgetSessionToken.organization_id` optional

* [#289](https://github.com/workos/workos-dotnet/pull/289) feat(generated)!: regenerate from spec (6 changes)

  **⚠️ Breaking**
  * **[admin_portal](https://workos.com/docs/reference/admin-portal)**:
    * SDK surface change: Symbol "IntentOptions" was removed
  * **[authorization](https://workos.com/docs/reference/fga)**:
    * SDK surface change: Symbol "PermissionCreatedData" was removed
  * **[connect](https://workos.com/docs/reference/workos-connect/standalone)**:
    * SDK surface change: Symbol "ConnectionOption" was removed
  * **[organization_domains](https://workos.com/docs/reference/domain-verification)**:
    * SDK surface change: Symbol "DomainVerificationIntentOptions" was removed
  * **[pipes](https://workos.com/docs/reference/pipes)**:
    * SDK surface change: Symbol "DataIntegrationCredentialsDto" was removed
  * **[sso](https://workos.com/docs/reference/sso)**:
    * SDK surface change: Symbol "SSOIntentOptions" was removed

## [5.5.0](https://github.com/workos/workos-dotnet/compare/v5.4.0...v5.5.0) (2026-07-06)

* [#281](https://github.com/workos/workos-dotnet/pull/281) fix(generated): regenerate from spec

  **Features**
  * **[user_management](https://workos.com/docs/reference/authkit/user)**:
    * Added model `UserRoleAssignmentSource`
    * Added `source` to `UserRoleAssignment`
    * Added enum `UserRoleAssignmentSourceType`
    * Added parameter `UserManagementAuthentication.authorize.max_age`
    * Added endpoint `GET /user_management/cors_origins`
    * Added endpoint `GET /user_management/redirect_uris`

  **Fixes**
  * Restore mistakenly removed CreateMagicAuth logic from previous release

## [5.4.0](https://github.com/workos/workos-dotnet/compare/v5.3.0...v5.4.0) (2026-07-02)

* [#275](https://github.com/workos/workos-dotnet/pull/275) fix(generated): regenerate from spec

  **Features**
  * **[pipes](https://workos.com/docs/reference/pipes)**:
    * Added model `DataIntegrationCredentialsResponse`
    * Added model `DataIntegrationCredentialsResponseCredential`
    * Added model `DataIntegrationsUpsertApiKeyRequest`
    * Added model `DataIntegrationsVendCredentialsRequest`
    * Added enum `DataIntegrationCredentialsResponseError`
    * Added endpoint `PUT /data-integrations/{slug}/api-key`
    * Added endpoint `POST /data-integrations/{slug}/credentials`

* [#277](https://github.com/workos/workos-dotnet/pull/277) fix(generated): regenerate from spec

  **⚠️ Breaking**
  * **[user_management](https://workos.com/docs/reference/authkit/user)**:
    * Removed model `SessionReauthenticated`
    * Removed model `SessionReauthenticatedData`
    * Removed model `SessionReauthenticatedDataImpersonator`
    * Removed enum `SessionReauthenticatedDataAuthMethod`
    * Removed enum `SessionReauthenticatedDataStatus`

  **Features**
  * **[webhooks](https://workos.com/docs/reference/webhooks)**:
    * Added `agent.registration.created` to `CreateWebhookEndpointEvents`
    * Added `agent.registration.claim.attempt.created` to `CreateWebhookEndpointEvents`
    * Added `agent.registration.claim.completed` to `CreateWebhookEndpointEvents`
    * Added `agent.registration.credential.issued` to `CreateWebhookEndpointEvents`
    * Added `agent.registration.organization.switched` to `CreateWebhookEndpointEvents`
    * Added `authentication.reauthentication_succeeded` to `CreateWebhookEndpointEvents`
    * Added `agent.registration.created` to `UpdateWebhookEndpointEvents`
    * Added `agent.registration.claim.attempt.created` to `UpdateWebhookEndpointEvents`
    * Added `agent.registration.claim.completed` to `UpdateWebhookEndpointEvents`
    * Added `agent.registration.credential.issued` to `UpdateWebhookEndpointEvents`
    * Added `agent.registration.organization.switched` to `UpdateWebhookEndpointEvents`
    * Added `authentication.reauthentication_succeeded` to `UpdateWebhookEndpointEvents`
  * **[webhooks](https://workos.com/docs/reference/webhooks)**:
    * Added `session.reauthenticated` to `CreateWebhookEndpointEvents`
    * Added `session.reauthenticated` to `UpdateWebhookEndpointEvents`
  * **[webhooks](https://workos.com/docs/reference/webhooks)**:
    * Added `pipes.connected_account.connection_failed` to `CreateWebhookEndpointEvents`
    * Added `pipes.connected_account.connection_failed` to `UpdateWebhookEndpointEvents`
  * **[user_management](https://workos.com/docs/reference/authkit/user)**:
    * Added model `UserRoleAssignmentSource`
    * Added `source` to `UserRoleAssignment`
    * Added enum `UserRoleAssignmentSourceType`
    * Added parameter `UserManagementAuthentication.authorize.max_age`
    * Added endpoint `GET /user_management/cors_origins`
    * Added endpoint `GET /user_management/redirect_uris`
  * **[audit_logs](https://workos.com/docs/reference/audit-logs)**:
    * Changed the format of `AuditLogExportCreation.range_start`
    * Changed the format of `AuditLogExportCreation.range_end`
  * **[audit_logs](https://workos.com/docs/reference/audit-logs)**:
    * Added `expired` to `AuditLogExportState`

  **Fixes**
  * **[admin_portal](https://workos.com/docs/reference/admin-portal)**:
    * Removed `intent_options` from `GenerateLink`
  * **[webhooks](https://workos.com/docs/reference/webhooks)**:
    * Removed `session.reauthenticated` from `CreateWebhookEndpointEvents`
    * Removed `session.reauthenticated` from `UpdateWebhookEndpointEvents`

* [#279](https://github.com/workos/workos-dotnet/pull/279) feat(generated): regenerate from spec (1 change)

  **Features**
  * **[pipes](https://workos.com/docs/reference/pipes)**:
    * Added model `DataIntegrationCredentialsDto`
    * Added model `CustomProviderDefinition`
    * Added model `CreateDataIntegration`
    * Added model `UpdateCustomProviderDefinition`
    * Added model `UpdateDataIntegration`
    * Added model `DataIntegration`
    * Added model `DataIntegrationList`
    * Added model `DataIntegrationListListMetadata`
    * Added model `DataIntegrationCredential`
    * Added model `DataIntegrationCustomProvider`
    * Added enum `DataIntegrationCredentialsType`
    * Added enum `CustomProviderDefinitionAuthenticateVia`
    * Added enum `UpdateCustomProviderDefinitionAuthenticateVia`
    * Added enum `DataIntegrationState`
    * Added enum `DataIntegrationCredentialType`
    * Added enum `DataIntegrationCustomProviderAuthenticateVia`
    * Added endpoint `GET /data-integrations`
    * Added endpoint `POST /data-integrations`
    * Added endpoint `GET /data-integrations/{slug}`
    * Added endpoint `PUT /data-integrations/{slug}`
    * Added endpoint `DELETE /data-integrations/{slug}`
    * Added endpoint `POST /user_management/users/{user_id}/connected_accounts/{slug}`
    * Added endpoint `PUT /user_management/users/{user_id}/connected_accounts/{slug}`

* [#280](https://github.com/workos/workos-dotnet/pull/280) feat(generated): regenerate from spec (2 changes)

  **Features**
  * **[user_management](https://workos.com/docs/reference/authkit/user)**:
    * Added model `SendRadarSmsChallenge`
    * Added model `SendRadarSmsChallengeResponse`
    * Added model `UrnWorkosOAuthGrantTypeRadarEmailChallengeCodeSessionAuthenticateRequest`
    * Added model `UrnWorkosOAuthGrantTypeRadarSmsChallengeCodeSessionAuthenticateRequest`
    * Added model `MagicAuthSendMagicAuthCodeAndReturnResponse`
    * Added model `UserCreateResponse`
    * Added `ip_address` to `CreateMagicCodeAndReturn`
    * Added `user_agent` to `CreateMagicCodeAndReturn`
    * Added `radar_auth_attempt_id` to `CreateMagicCodeAndReturn`
    * Added `signals_id` to `CreateMagicCodeAndReturn`
    * Added `ip_address` to `CreateUser`
    * Added `user_agent` to `CreateUser`
    * Added `signals_id` to `CreateUser`
    * Added `signals_id` to `AuthorizationCodeSessionAuthenticateRequest`
    * Added `signals_id` to `PasswordSessionAuthenticateRequest`
    * Added `radar_auth_attempt_id` to `PasswordSessionAuthenticateRequest`
    * Added `radar_auth_attempt_id` to `UrnWorkosOAuthGrantTypeMagicAuthCodeSessionAuthenticateRequest`
    * Added endpoint `POST /user_management/radar_challenges`
  * **[radar](https://workos.com/docs/reference/radar)**:
    * Added `signals_id` to `RadarStandaloneAssessRequest`

  **Fixes**
  * **[user_management](https://workos.com/docs/reference/authkit/user)**:
    * Changed request body for `UserManagementAuthentication.authenticate`
    * Changed response of `UserManagementUsers.create` from `User` to `UserCreateResponse`
    * Changed response of `UserManagementMagicAuth.sendMagicAuthCodeAndReturn` from `MagicAuth` to `MagicAuthSendMagicAuthCodeAndReturnResponse`

## [5.3.0](https://github.com/workos/workos-dotnet/compare/v5.2.0...v5.3.0) (2026-06-30)

* [#271](https://github.com/workos/workos-dotnet/pull/271) fix(generated): regenerate from spec

  **Fixes**
  * **[organization_membership](https://workos.com/docs/reference/authkit/organization-membership)**:
    * Added `roles` to organization membership models

## [5.2.0](https://github.com/workos/workos-dotnet/compare/v5.1.0...v5.2.0) (2026-06-17)

- [#268](https://github.com/workos/workos-dotnet/pull/268) feat(generated)!: regenerate from spec (12 changes)
  **⚠️ Breaking**
  - **[organization_membership](https://workos.com/docs/reference/authkit/organization-membership)**:
    - Changed response of `UserManagementOrganizationMembership.list` from `UserOrganizationMembership` to `UserOrganizationMembershipList`
  - **[pipes](https://workos.com/docs/reference/pipes)**:
    - SDK surface change: Type changed for "DataIntegrationAccessTokenResponseAccessToken.ExpiresAt" from "string?" to "DateTimeOffset?"
  - **[user_management](https://workos.com/docs/reference/authkit/user)**:
    - Changed response of `UserManagementInvitations.list` from `UserInvite` to `UserInviteList`
  - **[widgets](https://workos.com/docs/reference/widgets)**:
    - SDK surface change: Symbol "WidgetSessionTokenResponse" was removed

  **Features**
  - **[authorization](https://workos.com/docs/reference/fga)**:
    - Added model `ReplaceGroupRoleAssignmentEntry`
    - Added model `ReplaceGroupRoleAssignments`
    - Added model `DeleteGroupRoleAssignmentsByCriteria`
    - Added endpoint `POST /authorization/groups/{group_id}/role_assignments`
    - Added endpoint `PUT /authorization/groups/{group_id}/role_assignments`
    - Added endpoint `DELETE /authorization/groups/{group_id}/role_assignments`
    - Added endpoint `GET /authorization/groups/{group_id}/role_assignments/{role_assignment_id}`
    - Added endpoint `DELETE /authorization/groups/{group_id}/role_assignments/{role_assignment_id}`
  - **[client](https://workos.com/docs/reference)**:
    - Added model `ClientApiToken`
    - Added model `ClientApiTokenResponse`
    - Added service `Client`
  - **[connect](https://workos.com/docs/reference/workos-connect/standalone)**:
    - Added `auth_method` to `ConnectedAccount`
    - Added `api_key_last_4` to `ConnectedAccount`
    - Added enum `ConnectedAccountAuthMethod`
  - **[groups](https://workos.com/docs/reference/groups)**:
    - Added model `CreateGroupRoleAssignment`
    - Added model `GroupRoleAssignment`
    - Added model `GroupRoleAssignmentList`
    - Added model `GroupRoleAssignmentResource`
  - **[organization_membership](https://workos.com/docs/reference/authkit/organization-membership)**:
    - Added model `UserOrganizationMembershipList`
    - Added model `UserOrganizationMembershipListListMetadata`
  - **[pipes](https://workos.com/docs/reference/pipes)**:
    - Added model `DataIntegrationCredentials`
    - Added model `DataIntegrationConfigurationResponse`
    - Added model `DataIntegrationConfigurationListResponse`
    - Added model `ConfigureDataIntegrationBody`
    - Added `auth_methods` to `DataIntegrationsListResponseData`
    - Added `auth_method` to `DataIntegrationsListResponseDataConnectedAccount`
    - Added `api_key_last_4` to `DataIntegrationsListResponseDataConnectedAccount`
    - Added enum `DataIntegrationCredentialsCredentialsType`
    - Added enum `DataIntegrationsListResponseDataAuthMethods`
    - Added enum `DataIntegrationsListResponseDataConnectedAccountAuthMethod`
    - Added service `PipesProvider`
  - **[user_management](https://workos.com/docs/reference/authkit/user)**:
    - Added model `UserInviteList`
    - Added model `UserInviteListListMetadata`
    - Made `AuthorizationCodeSessionAuthenticateRequest.client_secret` optional
    - Made `RefreshTokenSessionAuthenticateRequest.client_secret` optional
  - **[widgets](https://workos.com/docs/reference/widgets)**:
    - Added `widgets:pipes:manage` to `WidgetSessionTokenScopes`

## [5.1.0](https://github.com/workos/workos-dotnet/compare/v5.0.0...v5.1.0) (2026-06-16)

### Bug Fixes

* **renovate:** explicitly enable minor and patch updates ([#261](https://github.com/workos/workos-dotnet/issues/261)) ([a8dd75f](https://github.com/workos/workos-dotnet/commit/a8dd75fb7b90840610bb2ea4dba40fab12e47426))
* use raw JWKS retriever instead of OIDC discovery retriever ([#267](https://github.com/workos/workos-dotnet/issues/267)) ([03c3b3d](https://github.com/workos/workos-dotnet/commit/03c3b3d248dbf5187c99d9b49828782e459efd20))

- [#263](https://github.com/workos/workos-dotnet/pull/263) feat(generated): regenerate from spec (9 changes)

**Features**

- **[api_keys](https://workos.com/docs/reference/authkit/api-keys)**:
  - Added model `ExpireApiKey`
  - Added model `ApiKeyUpdated`
  - Added model `ApiKeyUpdatedData`
  - Added model `ApiKeyUpdatedDataOwner`
  - Added model `UserApiKeyUpdatedDataOwner`
  - Added model `ApiKeyUpdatedDataPreviousAttribute`
  - Added endpoint `POST /api_keys/{id}/expire`
- **[audit_logs](https://workos.com/docs/reference/audit-logs)**:
  - Added `Snowflake` to `AuditLogConfigurationLogStreamType`
- **[connect](https://workos.com/docs/reference/workos-connect/standalone)**:
  - Added `name` to `UserObject`
- **[directory_sync](https://workos.com/docs/reference/directory-sync)**:
  - Added model `DsyncTokenCreated`
  - Added model `DsyncTokenCreatedData`
  - Added model `DsyncTokenRevoked`
  - Added model `DsyncTokenRevokedData`
- **[user_management](https://workos.com/docs/reference/authkit/user)**:
  - Added `name` to user management models
- **[webhooks](https://workos.com/docs/reference/webhooks)**:
  - Added `api_key.updated` to `CreateWebhookEndpointEvents`
  - Added `api_key.updated` to `UpdateWebhookEndpointEvents`

## [5.0.0](https://github.com/workos/workos-dotnet/compare/v4.0.1...v5.0.0) (2026-05-26)


### ⚠ BREAKING CHANGES

* **application_credentials:** Change LastUsedAt type from string to DateTimeOffset ([#259](https://github.com/workos/workos-dotnet/issues/259))
* **organization_membership:** Relocate organization membership operations to dedicated service ([#259](https://github.com/workos/workos-dotnet/issues/259))
* **radar:** Remove device_fingerprint and bot_score from Radar assessment ([#259](https://github.com/workos/workos-dotnet/issues/259))
* **user_management:** Change ScreenHint type from custom enum to RadarStandaloneAssessRequestAction ([#259](https://github.com/workos/workos-dotnet/issues/259))
* **api_keys:** Add expires_at field to API key models ([#259](https://github.com/workos/workos-dotnet/issues/259))

### Features

* **api_keys:** Add expires_at field to API key models ([#259](https://github.com/workos/workos-dotnet/issues/259)) ([eb608f5](https://github.com/workos/workos-dotnet/commit/eb608f55a346ec58665480cce25c2d05f8e454a9))
* **application_credentials:** Change LastUsedAt type from string to DateTimeOffset ([#259](https://github.com/workos/workos-dotnet/issues/259)) ([eb608f5](https://github.com/workos/workos-dotnet/commit/eb608f55a346ec58665480cce25c2d05f8e454a9))
* **organization_membership:** Relocate organization membership operations to dedicated service ([#259](https://github.com/workos/workos-dotnet/issues/259)) ([eb608f5](https://github.com/workos/workos-dotnet/commit/eb608f55a346ec58665480cce25c2d05f8e454a9))
* **radar:** Remove device_fingerprint and bot_score from Radar assessment ([#259](https://github.com/workos/workos-dotnet/issues/259)) ([eb608f5](https://github.com/workos/workos-dotnet/commit/eb608f55a346ec58665480cce25c2d05f8e454a9))
* **user_management:** Change ScreenHint type from custom enum to RadarStandaloneAssessRequestAction ([#259](https://github.com/workos/workos-dotnet/issues/259)) ([eb608f5](https://github.com/workos/workos-dotnet/commit/eb608f55a346ec58665480cce25c2d05f8e454a9))
* **vault:** Add new Vault service for encrypted object and key management ([#259](https://github.com/workos/workos-dotnet/issues/259)) ([eb608f5](https://github.com/workos/workos-dotnet/commit/eb608f55a346ec58665480cce25c2d05f8e454a9))
* **webhooks:** Add pipes connected account events to webhook endpoint events ([#259](https://github.com/workos/workos-dotnet/issues/259)) ([eb608f5](https://github.com/workos/workos-dotnet/commit/eb608f55a346ec58665480cce25c2d05f8e454a9))


### Bug Fixes

* **authorization:** Update role assignment listing options with filter parameters ([#259](https://github.com/workos/workos-dotnet/issues/259)) ([eb608f5](https://github.com/workos/workos-dotnet/commit/eb608f55a346ec58665480cce25c2d05f8e454a9))
* **sso:** Update loginHint documentation for custom SAML support ([#259](https://github.com/workos/workos-dotnet/issues/259)) ([eb608f5](https://github.com/workos/workos-dotnet/commit/eb608f55a346ec58665480cce25c2d05f8e454a9))

## [4.0.1](https://github.com/workos/workos-dotnet/compare/v4.0.0...v4.0.1) (2026-05-11)


### Bug Fixes

* **docs:** use Name FileNameFactory to avoid PathTooLongException ([a09ddde](https://github.com/workos/workos-dotnet/commit/a09ddde1d3508db689c498ae672e2adacabe96a1))
* hardening across webhooks, session, client, vault, passwordless ([#253](https://github.com/workos/workos-dotnet/issues/253)) ([6e4570c](https://github.com/workos/workos-dotnet/commit/6e4570ceecaa07ae6bd85dd21a844abcffb5d911))

## [4.0.0](https://github.com/workos/workos-dotnet/compare/v3.1.0...v4.0.0) (2026-05-06)


### ⚠ BREAKING CHANGES

* **user_management:** add user API key management and update models
* **api_keys:** refactor API key models for organization and user ownership
* **authorization:** replace RoleAssignment with UserRoleAssignment

### Features

* **api_keys:** refactor API key models for organization and user ownership ([b6f8e6e](https://github.com/workos/workos-dotnet/commit/b6f8e6e26927b161c51a3885a4e2ede833cadfe5))
* **authorization:** replace RoleAssignment with UserRoleAssignment ([b6f8e6e](https://github.com/workos/workos-dotnet/commit/b6f8e6e26927b161c51a3885a4e2ede833cadfe5))
* **docs:** add DocFX-based API reference site ([#251](https://github.com/workos/workos-dotnet/issues/251)) ([e19ff24](https://github.com/workos/workos-dotnet/commit/e19ff242a85d929107b47231fce1e5c48e2f4cd1))
* **events:** add admin_portal event actor source ([b6f8e6e](https://github.com/workos/workos-dotnet/commit/b6f8e6e26927b161c51a3885a4e2ede833cadfe5))
* **user_management:** add user API key management and update models ([b6f8e6e](https://github.com/workos/workos-dotnet/commit/b6f8e6e26927b161c51a3885a4e2ede833cadfe5))
* **vault:** add BYOK key deleted event and consolidate key provider enum ([b6f8e6e](https://github.com/workos/workos-dotnet/commit/b6f8e6e26927b161c51a3885a4e2ede833cadfe5))

## [3.1.0](https://github.com/workos/workos-dotnet/compare/v3.0.2...v3.1.0) (2026-04-28)


### Features

* **generated:** Add Groups and Waitlist APIs, improve event deserialization ([#245](https://github.com/workos/workos-dotnet/issues/245)) ([63e939d](https://github.com/workos/workos-dotnet/commit/63e939d243150812f2a94a0602e298ea1e919b31))


### Bug Fixes

* Honor EnumMember attribute in query-string serialization ([#241](https://github.com/workos/workos-dotnet/issues/241)) ([6c2789a](https://github.com/workos/workos-dotnet/commit/6c2789ae005b9668368b36523f5e30196742e911))
* Update test to match renamed DeleteResourceByExternalId method ([4ceb3de](https://github.com/workos/workos-dotnet/commit/4ceb3dea35a7886cbcdb48b9dcfb74865b79000e))

## [3.0.2](https://github.com/workos/workos-dotnet/compare/v3.0.1...v3.0.2) (2026-04-24)


### Bug Fixes

* Correct request param placement for POST endpoints ([#237](https://github.com/workos/workos-dotnet/issues/237)) ([c6e307a](https://github.com/workos/workos-dotnet/commit/c6e307a3db6e93a77bd29f36ad6fa34f6b9412a3))

## [3.0.1](https://github.com/workos/workos-dotnet/compare/v3.0.0...v3.0.1) (2026-04-21)


### Bug Fixes

* adjust type definitions ([f119a1d](https://github.com/workos/workos-dotnet/commit/f119a1d34a84de50e65483c92727461f3e8c65de))

## [3.0.0](https://github.com/workos/workos-dotnet/compare/v2.12.0...v3.0.0) (2026-04-20)

This is the next major release of the WorkOS .NET SDK (`v3`), rebuilt on top of our OpenAPI specifications for a more consistent and maintainable API surface.

### High-Level Changes

- **Runtime target raised to .NET 8** — `netstandard2.0` and `net461` are no longer supported
- **Global configuration renamed** — `WorkOS` → `WorkOSConfiguration`
- **`ClientId` configured once on the client** — no longer passed per-call for SSO/AuthKit/UserManagement auth helpers
- **Standardized method names** — services now expose `List`, `Create`, `Get`, `Update`, `Delete` instead of service-prefixed variants (e.g. `GetOrganization` → `Get`)
- **Option classes follow `{Service}{Action}Options` convention** — e.g. `CreateOrganizationOptions` → `OrganizationsCreateOptions`
- **Path identifiers moved to method arguments** — IDs are no longer embedded in option objects
- **Typed exceptions for API errors** — `ApiException`, `NotFoundException`, `RateLimitExceededException`, etc.
- **Automatic retries and idempotency headers** — the client runtime handles retries and adds `Idempotency-Key` to POST requests by default
- **`RequestOptions` replaces ad hoc idempotency arguments** — supports per-request API key and retry overrides
- **Service renames** — `PortalService` → `AdminPortalService`, `MfaService` → `MultiFactorAuthService`, `AuditTrailService` split into `AuditLogsService` + `EventsService`

For detailed before/after code examples and step-by-step upgrade instructions, see the [V3 Migration Guide](./docs/V3_MIGRATION_GUIDE.md).

## [2.12.0](https://github.com/workos/workos-dotnet/compare/v2.11.0...v2.12.0) (2026-03-30)


### Features

* Add Passkey authentication method and expand OAuth providers ([#227](https://github.com/workos/workos-dotnet/issues/227)) ([e7e236e](https://github.com/workos/workos-dotnet/commit/e7e236e01a12d752bb609c41c8d4f39326f19a1b))

## [2.11.0](https://github.com/workos/workos-dotnet/compare/v2.10.1...v2.11.0) (2026-03-05)


### Features

* Implement user management ([#199](https://github.com/workos/workos-dotnet/issues/199)) ([77843d0](https://github.com/workos/workos-dotnet/commit/77843d016e2e345fcbc198df66b17abb72c02665))


### Bug Fixes

* Add release-please for automated releases ([#216](https://github.com/workos/workos-dotnet/issues/216)) ([14b7298](https://github.com/workos/workos-dotnet/commit/14b7298f6fc4c4780bfff6be7cf3aa62530794fc))
* Update `Newtonsoft.Json` to fix CVE error ([#200](https://github.com/workos/workos-dotnet/issues/200)) ([d36e686](https://github.com/workos/workos-dotnet/commit/d36e6866633dd5e872b10f002506d1108dff5ba9))
* update renovate rules ([#213](https://github.com/workos/workos-dotnet/issues/213)) ([30a91d8](https://github.com/workos/workos-dotnet/commit/30a91d8b41b35ef7183cd1926a483a3a2da85971))
