using UnityEngine;

namespace ZombieRush.Data
{
    /// Which body animation set the player plays for each kind of gun (Mixamo clips, built by
    /// "Zombie Rush/Player/Set Up Mixamo Clips"). CharacterBodyAnimator swaps to it when the gun changes.
    [CreateAssetMenu(fileName = "PlayerClipSetConfig", menuName = "Zombie Rush/Player Clip Set Config")]
    public class PlayerClipSetConfig : ScriptableObject
    {
        [Tooltip("Rifle body animations (also used by any gun without its own set).")]
        public RuntimeAnimatorController rifle;
        [Tooltip("Pistol body animations.")]
        public RuntimeAnimatorController pistol;
        [Tooltip("Shotgun body animations. Empty = the rifle set.")]
        public RuntimeAnimatorController shotgun;

        [Header("Calm torso while moving")]
        [Tooltip("Animator layer (spine, chest, head) that plays the set's standing idle over the moving clips.")]
        public string torsoLayer = "TorsoSteady";
        [Tooltip("How much of the standing torso is mixed in while walking or running on the ground (0 = the clip's own " +
                 "sway and lean, 1 = upright and still). Off while crouching, in the air and dead.")]
        [Range(0f, 1f)] public float torsoSteady = 0.5f;
    }
}
