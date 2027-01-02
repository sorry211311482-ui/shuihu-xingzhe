#if UNITY_5_3_OR_NEWER
using UnityEngine;
namespace Xingzhe.Arena
{
    [DefaultExecutionOrder(100)]
    public sealed class HighwayPreview:MonoBehaviour
    {
        public bool ShiHengDuel;

        void Start()=>GetComponent<JingyanggangDriver>().PreviewHighway(ShiHengDuel);
    }
}
#endif
