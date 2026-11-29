/** Auth Types — organizer authentication (contracts/auth-api.md, base `api/auth`) */

/** Organizer returned by register, login and `PUT /me` */
export interface AuthUser {
  /** Organizer id (claim `sub` of the JWT) */
  userId: number;
  name: string;
  email: string;
}

/** Organizer returned by `GET /me` */
export interface UserProfile extends AuthUser {
  /** Account creation date (ISO-8601) */
  createdAt: string;
}

/**
 * Session returned by register and login, stored as-is in localStorage (`viralt:auth`,
 * data-model §5).
 */
export interface AuthSession {
  /** JWT HS256, sent as `Authorization: Bearer {token}` */
  token: string;
  /** Expiration in UTC ISO-8601, equal to the JWT `exp` */
  expiresAt: string;
  user: AuthUser;
}

/** `POST /register` body */
export interface RegisterInfo {
  name: string;
  email: string;
  password: string;
}

/** `POST /login` body */
export interface LoginInfo {
  email: string;
  password: string;
}

/** `PUT /me` body */
export interface UpdateProfileInfo {
  name: string;
  email: string;
}

/** `POST /change-password` body */
export interface ChangePasswordInfo {
  currentPassword: string;
  newPassword: string;
}

/** `POST /forgot-password` body */
export interface ForgotPasswordInfo {
  email: string;
}

/** `POST /reset-password` body (`token` comes from the e-mail link `?token=`) */
export interface ResetPasswordInfo {
  token: string;
  newPassword: string;
}

/** Status-only result; also the error body of the API (`{ sucesso: false, mensagem, erros }`) */
export interface StatusResult {
  sucesso: boolean;
  mensagem: string | null;
  erros: string[] | null;
}

/**
 * Result of an AuthContext method. `status` is the HTTP status of a failed call (401, 409, 429…),
 * so the screen can pick a translated message; it is 0 for network errors.
 */
export interface AuthActionResult extends StatusResult {
  status: number;
}

/** Password rules of the backend (AuthService.ValidatePassword) */
export const PASSWORD_MIN_LENGTH = 8;
export const PASSWORD_MAX_LENGTH = 128;

/** True when the password meets the backend rules: 8 to 128 chars, a letter and a digit. */
export const isValidPassword = (password: string): boolean =>
  password.length >= PASSWORD_MIN_LENGTH &&
  password.length <= PASSWORD_MAX_LENGTH &&
  /\p{L}/u.test(password) &&
  /\d/.test(password);
