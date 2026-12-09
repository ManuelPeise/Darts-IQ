namespace Shared.Enums
{
    public enum AuthErrorTypeEnum
    {
        InvalidCredentials,
        InvalidRefreshToken,
        UserAlreadyExists,
        UserNotFound,
        AccountNotActivated,
        InvalidActivationToken,
        InvalidCurrentPassword,
        InvalidPasswordResetToken
    }
}
