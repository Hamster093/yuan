using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

[Serializable]
public sealed class StoredAccount
{
    public string key;
    public int id;
    public string nickname;
    public string lastLoginUtc;
}

[Serializable]
public sealed class StoredFriend
{
    public int a;
    public int b;
}

[Serializable]
public sealed class StoredRequest
{
    public int from;
    public int to;
}

[Serializable]
public sealed class StoredChat
{
    public int from;
    public int to;
    public string fromName;
    public string text;
    public string timeUtc;
}

[Serializable]
public sealed class SocialStoreData
{
    public int nextId = 1;
    public List<StoredAccount> accounts = new List<StoredAccount>();
    public List<StoredFriend> friends = new List<StoredFriend>();
    public List<StoredRequest> requests = new List<StoredRequest>();
    public List<StoredChat> world = new List<StoredChat>();
    public List<StoredChat> privateChat = new List<StoredChat>();
}

/// <summary>
/// 主机侧社交持久化：账号映射、好友、申请、最近聊天。
/// 文件：Application.persistentDataPath/social/social_store.json
///
/// 只由服务器读写；客户端本地账号在 AccountStore 里。
/// </summary>
public static class SocialPersistence
{
    private const string FolderName = "social";
    private const string FileName = "social_store.json";
    private const int MaxWorldMessages = 50;
    private const int MaxPrivateMessages = 200;

    private static SocialStoreData _data;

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
                _data = JsonUtility.FromJson<SocialStoreData>(json);
            }
        }
        catch (Exception exception)
        {
            Debug.LogWarning($"[SOCIAL] 读取社交存档失败：{exception.Message}");
        }

        if (_data == null) _data = new SocialStoreData();
        if (_data.accounts == null) _data.accounts = new List<StoredAccount>();
        if (_data.friends == null) _data.friends = new List<StoredFriend>();
        if (_data.requests == null) _data.requests = new List<StoredRequest>();
        if (_data.world == null) _data.world = new List<StoredChat>();
        if (_data.privateChat == null) _data.privateChat = new List<StoredChat>();
    }

    // ---------------------------------------------------------------- 账号

    public static int GetOrCreateAccount(string accountKey, string nickname, out string displayName)
    {
        EnsureLoaded();

        accountKey = (accountKey ?? string.Empty).Trim();
        if (accountKey.Length == 0) accountKey = "guest";
        if (accountKey.Length > 64) accountKey = accountKey.Substring(0, 64);

        nickname = (nickname ?? string.Empty).Trim();
        if (nickname.Length == 0) nickname = "玩家";
        if (nickname.Length > 12) nickname = nickname.Substring(0, 12);

        StoredAccount account = null;

        foreach (var candidate in _data.accounts)
        {
            if (candidate != null && candidate.key == accountKey)
            {
                account = candidate;
                break;
            }
        }

        if (account == null)
        {
            account = new StoredAccount
            {
                key = accountKey,
                id = _data.nextId++,
                nickname = nickname,
            };

            _data.accounts.Add(account);
        }
        else
        {
            account.nickname = nickname;
        }

        account.lastLoginUtc = DateTime.UtcNow.ToString("o");
        Save();

        displayName = account.nickname;
        return account.id;
    }

    public static string GetNickname(int playerId)
    {
        EnsureLoaded();

        foreach (var account in _data.accounts)
        {
            if (account != null && account.id == playerId)
            {
                return string.IsNullOrEmpty(account.nickname) ? "玩家" + playerId : account.nickname;
            }
        }

        return "玩家" + playerId;
    }

    public static bool HasAccount(int playerId)
    {
        EnsureLoaded();

        foreach (var account in _data.accounts)
        {
            if (account != null && account.id == playerId) return true;
        }

        return false;
    }

    // ---------------------------------------------------------------- 好友

    public static bool AreFriends(int a, int b)
    {
        EnsureLoaded();
        if (a == b) return false;

        int low = Mathf.Min(a, b);
        int high = Mathf.Max(a, b);

        foreach (var friend in _data.friends)
        {
            if (friend != null && friend.a == low && friend.b == high) return true;
        }

        return false;
    }

    public static void AddFriend(int a, int b)
    {
        EnsureLoaded();
        if (a == b || AreFriends(a, b)) return;

        int low = Mathf.Min(a, b);
        int high = Mathf.Max(a, b);

        _data.friends.Add(new StoredFriend { a = low, b = high });
        RemoveRequest(a, b);
        RemoveRequest(b, a);
        Save();
    }

    public static void RemoveFriend(int a, int b)
    {
        EnsureLoaded();

        int low = Mathf.Min(a, b);
        int high = Mathf.Max(a, b);

        for (int i = _data.friends.Count - 1; i >= 0; i--)
        {
            var friend = _data.friends[i];
            if (friend == null || (friend.a == low && friend.b == high)) _data.friends.RemoveAt(i);
        }

        Save();
    }

    public static List<int> GetFriends(int playerId)
    {
        EnsureLoaded();

        var result = new List<int>();

        foreach (var friend in _data.friends)
        {
            if (friend == null) continue;

            if (friend.a == playerId) result.Add(friend.b);
            else if (friend.b == playerId) result.Add(friend.a);
        }

        result.Sort();
        return result;
    }

    // ---------------------------------------------------------------- 申请

    public static bool AddRequest(int from, int to)
    {
        EnsureLoaded();
        if (from == to || AreFriends(from, to)) return false;

        foreach (var request in _data.requests)
        {
            if (request != null && request.from == from && request.to == to) return false;
        }

        _data.requests.Add(new StoredRequest { from = from, to = to });
        Save();
        return true;
    }

    public static void RemoveRequest(int from, int to)
    {
        EnsureLoaded();

        for (int i = _data.requests.Count - 1; i >= 0; i--)
        {
            var request = _data.requests[i];
            if (request == null || (request.from == from && request.to == to)) _data.requests.RemoveAt(i);
        }

        Save();
    }

    public static List<int> GetRequests(int playerId)
    {
        EnsureLoaded();

        var result = new List<int>();

        foreach (var request in _data.requests)
        {
            if (request != null && request.to == playerId) result.Add(request.from);
        }

        result.Sort();
        return result;
    }

    public static bool HasRequest(int from, int to)
    {
        EnsureLoaded();

        foreach (var request in _data.requests)
        {
            if (request != null && request.from == from && request.to == to) return true;
        }

        return false;
    }

    // ---------------------------------------------------------------- 聊天

    public static void AddWorld(int from, string fromName, string text)
    {
        EnsureLoaded();

        _data.world.Add(new StoredChat
        {
            from = from,
            fromName = fromName,
            text = text,
            timeUtc = DateTime.UtcNow.ToString("o"),
        });

        if (_data.world.Count > MaxWorldMessages)
        {
            _data.world.RemoveRange(0, _data.world.Count - MaxWorldMessages);
        }

        Save();
    }

    public static void AddPrivate(int from, int to, string fromName, string text)
    {
        EnsureLoaded();

        _data.privateChat.Add(new StoredChat
        {
            from = from,
            to = to,
            fromName = fromName,
            text = text,
            timeUtc = DateTime.UtcNow.ToString("o"),
        });

        if (_data.privateChat.Count > MaxPrivateMessages)
        {
            _data.privateChat.RemoveRange(0, _data.privateChat.Count - MaxPrivateMessages);
        }

        Save();
    }

    public static List<StoredChat> GetWorldHistory()
    {
        EnsureLoaded();
        return new List<StoredChat>(_data.world);
    }

    public static List<StoredChat> GetPrivateHistory(int playerId)
    {
        EnsureLoaded();

        var result = new List<StoredChat>();

        foreach (var message in _data.privateChat)
        {
            if (message == null) continue;
            if (message.from == playerId || message.to == playerId) result.Add(message);
        }

        if (result.Count > 50) result.RemoveRange(0, result.Count - 50);

        return result;
    }

    // ---------------------------------------------------------------- 写盘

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
            Debug.LogError($"[SOCIAL] 保存社交存档失败：{exception.Message}");
        }
    }
}
