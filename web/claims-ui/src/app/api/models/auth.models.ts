import { Guid, IsoDateTime } from './common.models';
import { UserRole } from './enums';

/** `POST /api/auth/token` body. */
export interface AccessTokenRequest {
  userName: string;
}

/** A signed-in user (`GET /api/auth/me`). */
export interface CurrentUser {
  id: Guid;
  userName: string;
  displayName: string;
  email: string;
  role: UserRole;
}

/** `POST /api/auth/token` response: a signed JWT and its user. */
export interface AccessToken {
  accessToken: string;
  expiresAt: IsoDateTime;
  user: CurrentUser;
}
