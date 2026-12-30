using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Configuration;

namespace EnterpriseProjectManagement.Infrastructure.Authentication;

public static class JwtSecretProvider
{
    public const string ConfigurationKey = "JwtSettings:Secret";
    public const int MinimumSecretBytes = 32;

    public static bool EnsureConfigured(IConfiguration configuration, bool allowGeneratedSecret)
    {
        var secret = configuration[ConfigurationKey];
        if (string.IsNullOrWhiteSpace(secret))
        {
            if (!allowGeneratedSecret)
            {
                throw new InvalidOperationException(
                    "Chưa cấu hình khóa ký JWT. Hãy đặt biến môi trường JwtSettings__Secret (tối thiểu 32 byte).");
            }

            configuration[ConfigurationKey] = Convert.ToBase64String(RandomNumberGenerator.GetBytes(64));
            return true;
        }

        if (Encoding.UTF8.GetByteCount(secret) < MinimumSecretBytes)
        {
            throw new InvalidOperationException(
                $"Khóa ký JWT quá ngắn. JwtSettings:Secret cần tối thiểu {MinimumSecretBytes} byte.");
        }

        return false;
    }

    public static byte[] GetSigningKey(IConfiguration configuration)
    {
        var secret = configuration[ConfigurationKey];
        if (string.IsNullOrWhiteSpace(secret))
        {
            throw new InvalidOperationException("Chưa cấu hình khóa ký JWT (JwtSettings:Secret).");
        }

        return Encoding.UTF8.GetBytes(secret);
    }
}
