import {
  EMAIL_NOT_CONFIRMED_CODE, getApiUrl, getHeaders, handleUnauthorized, notifyEmailNotConfirmed, panelError, readApiError,
} from './apiHelpers';

interface GraphQLResponse<T> {
  data: T;
  errors?: Array<{ message: string; extensions?: { code?: string } }>;
}

/** HotChocolate error code of a field that requires authentication ([Authorize]). */
const AUTH_NOT_AUTHENTICATED = 'AUTH_NOT_AUTHENTICATED';

/**
 * POST a GraphQL query. With `auth`, sends `Authorization: Bearer {token}`; a 401 (or an
 * AUTH_NOT_AUTHENTICATED error) clears the session and sends the organizer to the login.
 */
export async function graphqlQuery<T>(
  endpoint: string,
  query: string,
  variables?: Record<string, unknown>,
  auth: boolean = false
): Promise<T> {
  const url = `${getApiUrl()}${endpoint}`;
  const response = await fetch(url, {
    method: 'POST',
    headers: getHeaders(auth),
    body: JSON.stringify({ query, variables }),
  });

  if (response.status === 401) {
    if (auth) handleUnauthorized();
    throw new Error('Unauthorized');
  }

  if (!response.ok) {
    const error = await readApiError(response);
    throw auth ? panelError(error) : error;
  }

  const json: GraphQLResponse<T> = await response.json();

  if (json.errors && json.errors.length > 0) {
    if (auth && json.errors.some((e) => e.extensions?.code === AUTH_NOT_AUTHENTICATED)) {
      handleUnauthorized();
      throw new Error('Unauthorized');
    }
    // Feature 016: admin queries of an account whose e-mail is not confirmed.
    if (auth && json.errors.some((e) => e.extensions?.code === EMAIL_NOT_CONFIRMED_CODE)) {
      notifyEmailNotConfirmed();
    }
    throw new Error(json.errors.map(e => e.message).join(', '));
  }

  return json.data;
}

export const GRAPHQL_ADMIN = '/graphql';
export const GRAPHQL_PUBLIC = '/graphql';
