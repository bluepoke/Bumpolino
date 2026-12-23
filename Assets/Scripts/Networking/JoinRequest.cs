using Unity.Netcode;

namespace Bumpolino.Networking
{
    /// <summary>Tells the Host how many Players sit at the PC that has just connected.</summary>
    public struct JoinRequest : ICustomMessage
    {
        public int PlayerCount;
    }
}
