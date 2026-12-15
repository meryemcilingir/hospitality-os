import { SessionResponse } from '@hos/shared/api-client';

/** A session response as the API returns it, valid for 15 minutes from `now`. */
export function sessionResponse(overrides: Partial<SessionResponse> = {}, now = Date.now()): SessionResponse {
  return {
    accessToken: 'access-1',
    accessTokenExpiresAt: new Date(now + 15 * 60_000).toISOString(),
    user: {
      id: 'u-1',
      email: 'reception@aurora.test',
      displayName: 'Ada Reception',
      locale: 'en',
      isPlatformAdmin: false,
    },
    tenantId: 't-1',
    propertyId: 'p-1',
    roleAssignments: [{ tenantId: 't-1', roleCode: 'REC', scopeType: 'Property', scopeId: 'p-1' }],
    tenants: [{ id: 't-1', name: 'Aurora Hotels', properties: [{ id: 'p-1', name: 'Aurora Istanbul' }], accent: null }],
    ...overrides,
  };
}
