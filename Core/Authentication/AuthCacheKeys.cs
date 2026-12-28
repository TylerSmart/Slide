namespace App.Core.Authentication;

public static class AuthCacheKeys
{
    public static string SecurityStamp(Guid userId) => $"user_sec_stamp_{userId:N}";
}
