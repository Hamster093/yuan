using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using UnityEngine;

[Serializable]
public sealed class LocalAccount
{
    public string username;
    public string passwordHash;
    public string salt;
    public string accountKey;
    public string nickname;
    public string lastLoginUtc;
}

[Serializable]
public sealed class LocalAccountFile
{
    public List<LocalAccount> accounts = new List<LocalAccount>();
    public string lastUsername;
}

/// <summary>
/// 客户端本地账号：只用于演示登录（方案 B）。
/// 文件在 Application.persistentDataPath/social/client_accounts.json。
/// 密码只存 SHA256(salt + ":" + password)，不存明文。
/// </summary>
public static class AccountStore
{
    private const string FolderName = "social";
    private const string FileName = "client_accounts.json";

    private static LocalAccountFile _data;

    public static string FolderPath => Path.Combine(Application.persistentDataPath, FolderName);

    public static string FilePath => Path.Combine(FolderPath, FileName);

    public static void EnsureLoaded()
    {
        if (_data != null) return;

        try
        {
            if (File.Exists(FilePath))
            {
                string json = File.ReadAllText(FilePath, Encoding.UTF8);
                _data = JsonUtility.FromJson<LocalAccountFile>(json);
            }
        }
        catch (Exception exception)
        {
            Debug.LogWarning($"[ACCOUNT] 读取本地账号失败：{exception.Message}");
        }

        if (_data == null) _data = new LocalAccountFile();
        if (_data.accounts == null) _data.accounts = new List<LocalAccount>();
    }

    public static LocalAccount GetLastAccount()
    {
        EnsureLoaded();

        if (string.IsNullOrEmpty(_data.lastUsername)) return null;

        foreach (var account in _data.accounts)
        {
            if (account != null && account.username == _data.lastUsername) return account;
        }

        return null;
    }

    public static bool TryLogin(string username, string password, out LocalAccount account, out string error)
    {
        var guard = AcquireLock();

        if (guard == null)
        {
            account = null;
            error = "账号文件正被另一个客户端占用，请稍后重试";
            return false;
        }

        try
        {
            return TryLoginCore(username, password, out account, out error);
        }
        finally
        {
            guard.Dispose();
        }
    }

    private static bool TryLoginCore(string username, string password, out LocalAccount account, out string error)
    {
        // 两个客户端可能共用同一份本地账号文件，操作前重新读一次，避免覆盖对方刚注册的账号
        Reload();

        account = null;
        error = string.Empty;

        username = (username ?? string.Empty).Trim();

        if (username.Length == 0)
        {
            error = "请输入账号";
            return false;
        }

        LocalAccount found = null;

        foreach (var candidate in _data.accounts)
        {
            if (candidate != null && string.Equals(candidate.username, username, StringComparison.OrdinalIgnoreCase))
            {
                found = candidate;
                break;
            }
        }

        if (found == null)
        {
            error = "账号不存在";
            return false;
        }

        if (!string.Equals(found.passwordHash, Hash(found.salt, password ?? string.Empty), StringComparison.Ordinal))
        {
            error = "密码错误";
            return false;
        }

        found.lastLoginUtc = DateTime.UtcNow.ToString("o");
        _data.lastUsername = found.username;
        Save();

        account = found;
        return true;
    }

    public static bool TryRegister(string username, string password, string nickname, out LocalAccount account, out string error)
    {
        var guard = AcquireLock();

        if (guard == null)
        {
            account = null;
            error = "账号文件正被另一个客户端占用，请稍后重试";
            return false;
        }

        try
        {
            return TryRegisterCore(username, password, nickname, out account, out error);
        }
        finally
        {
            guard.Dispose();
        }
    }

    private static bool TryRegisterCore(string username, string password, string nickname, out LocalAccount account, out string error)
    {
        Reload();

        account = null;
        error = string.Empty;

        username = (username ?? string.Empty).Trim();
        nickname = (nickname ?? string.Empty).Trim();

        if (username.Length < 3 || username.Length > 16)
        {
            error = "账号长度需要 3~16";
            return false;
        }

        if ((password ?? string.Empty).Length < 4 || password.Length > 32)
        {
            error = "密码长度需要 4~32";
            return false;
        }

        if (nickname.Length == 0 || nickname.Length > 12)
        {
            error = "昵称长度需要 1~12";
            return false;
        }

        foreach (var candidate in _data.accounts)
        {
            if (candidate != null && string.Equals(candidate.username, username, StringComparison.OrdinalIgnoreCase))
            {
                error = "账号已存在";
                return false;
            }
        }

        string salt = Guid.NewGuid().ToString("N");

        var created = new LocalAccount
        {
            username = username,
            salt = salt,
            passwordHash = Hash(salt, password),
            accountKey = Guid.NewGuid().ToString("N"),
            nickname = nickname,
            lastLoginUtc = DateTime.UtcNow.ToString("o"),
        };

        _data.accounts.Add(created);
        _data.lastUsername = created.username;
        Save();

        account = created;
        return true;
    }

    /// <summary>两个客户端共用同一份本地账号文件时，用独占锁串行化读改写。</summary>
    private static FileStream AcquireLock()
    {
        try
        {
            Directory.CreateDirectory(FolderPath);
        }
        catch (Exception)
        {
            return null;
        }

        string lockPath = Path.Combine(FolderPath, "client_accounts.lock");

        for (int attempt = 0; attempt < 20; attempt++)
        {
            try
            {
                return new FileStream(lockPath, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
            }
            catch (IOException)
            {
                Thread.Sleep(50);
            }
            catch (UnauthorizedAccessException)
            {
                Thread.Sleep(50);
            }
        }

        return null;
    }

    private static void Reload()
    {
        _data = null;
        EnsureLoaded();
    }

    private static void Save()
    {
        try
        {
            Directory.CreateDirectory(FolderPath);

            string json = JsonUtility.ToJson(_data, true);
            string temp = FilePath + ".tmp";

            File.WriteAllText(temp, json, new UTF8Encoding(false));

            if (File.Exists(FilePath)) File.Replace(temp, FilePath, null);
            else File.Move(temp, FilePath);
        }
        catch (Exception exception)
        {
            Debug.LogError($"[ACCOUNT] 保存本地账号失败：{exception.Message}");
        }
    }

    private static string Hash(string salt, string password)
    {
        using (var sha = SHA256.Create())
        {
            byte[] bytes = sha.ComputeHash(Encoding.UTF8.GetBytes($"{salt}:{password}"));
            var builder = new StringBuilder(bytes.Length * 2);

            foreach (byte value in bytes) builder.Append(value.ToString("x2"));

            return builder.ToString();
        }
    }
}

/// <summary>当前登录账号（进程级）。</summary>
public static class AccountSession
{
    public static LocalAccount Current { get; private set; }

    public static bool IsLoggedIn => Current != null;

    /// <summary>未登录时给主机一个临时身份，避免联机直接报错。</summary>
    public static string GuestKey { get; } = "guest-" + Guid.NewGuid().ToString("N");

    public static string GuestNickname => "玩家";

    public static void Set(LocalAccount account)
    {
        Current = account;
    }

    public static void Clear()
    {
        Current = null;
    }
}
