import type {
  AccessTokenResponse,
  ForgotPasswordResponse,
  MessageResponse,
  RegisterResponse,
} from '../types/api'
import { apiRequest } from '../lib/http'

export const authApi = {
  register: (input: { name: string; email: string; password: string }) =>
    apiRequest<RegisterResponse>('/auth/register', {
      method: 'POST',
      body: input,
      authenticated: false,
      noRefresh: true,
    }),

  verifyEmail: (token: string) =>
    apiRequest<MessageResponse>('/auth/verify-email', {
      method: 'POST',
      body: { token },
      authenticated: false,
      noRefresh: true,
    }),

  forgotPassword: (email: string) =>
    apiRequest<ForgotPasswordResponse>('/auth/forgot-password', {
      method: 'POST',
      body: { email },
      authenticated: false,
      noRefresh: true,
    }),

  resetPassword: (token: string, newPassword: string) =>
    apiRequest<MessageResponse>('/auth/reset-password', {
      method: 'POST',
      body: { token, newPassword },
      authenticated: false,
      noRefresh: true,
    }),

  login: (email: string, password: string, rememberMe: boolean) =>
    apiRequest<AccessTokenResponse>('/auth/login', {
      method: 'POST',
      body: { email, password, rememberMe },
      authenticated: false,
      noRefresh: true,
    }),
}
