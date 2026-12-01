using UnityEngine;

namespace ZombieRush.Data
{
    /// The body clip the match intro plays on everyone in the helicopter: sitting in the open cabin door, facing out,
    /// one leg over the edge, the other knee up with the pistol hanging from the hand over it (Blender/player_anim.py
    /// DOORS["Sit_Door"]). Lives in Resources (ZombieRush/Cutscene/IntroMoves); IntroClipsTools fills it from
    /// ShadowOperative_Sit.fbx.
    [CreateAssetMenu(fileName = "IntroMoves", menuName = "Zombie Rush/Intro Move Clips")]
    public class IntroMoveClips : ScriptableObject
    {
        public const string ResourcePath = "ZombieRush/Cutscene/IntroMoves";

        public AnimationClip sit;
        [Tooltip("The ledge the clip sits on, metres in game: its top above the body's origin (0 for the door clip: it sits on the floor).")]
        public float seatHeight = 0.34f;
        [Tooltip("The ledge's edge, metres in game ahead of the body's origin (0 for the door clip: its origin is on the sill).")]
        public float seatEdge = 0.21f;
    }
}
