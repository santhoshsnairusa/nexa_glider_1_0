namespace NexaService.Application.Features.Auth.DTOs;

public sealed record ForgotPasswordRequest(string Email);
public sealed record ResetPasswordRequest(string Email, string Token, string Password);
public sealed record VerifyEmailRequest(string Email, string Token);
public sealed record ResendVerificationRequest(string Email);
