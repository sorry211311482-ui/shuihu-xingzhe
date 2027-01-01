#if UNITY_5_3_OR_NEWER
using UnityEngine;
namespace Xingzhe.Arena
{
    [DefaultExecutionOrder(100)]
    public sealed class HighwayPreview:MonoBehaviour
    {
        void Start()=>GetComponent<JingyanggangDriver>().PreviewHighway();
    }
}
#endif
