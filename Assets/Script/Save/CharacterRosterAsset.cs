using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 角色名册资产：放在 Resources/CharacterRoster.asset，运行时自动加载。
///
/// 注意：文件名必须与类名一致，否则 Unity 生成不了 MonoScript，
/// 资产会变成 "Missing script"。所以这个类单独放在 CharacterRosterAsset.cs。
/// </summary>
[CreateAssetMenu(menuName = "角色/角色名册", fileName = "CharacterRoster")]
public sealed class CharacterRosterAsset : ScriptableObject
{
    [SerializeField] private List<PlayableCharacter> characters = new List<PlayableCharacter>();

    public IReadOnlyList<PlayableCharacter> Characters => characters;
}
