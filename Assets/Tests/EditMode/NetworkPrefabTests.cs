using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEditor;

namespace Bumpolino.Tests
{
    /// <summary>What the Host and the Server share with the other PCs.</summary>
    public class NetworkPrefabTests
    {
        [Test]
        public void All_of_them_are_already_known_in_the_menu()
        {
            var shared = Directory.GetFiles("Assets/Prefabs", "Network *.prefab").Select(path => path.Replace('\\', '/')).ToArray();
            Assert.That(shared, Is.Not.Empty);
            Assert.That(shared, Is.SubsetOf(AssetDatabase.GetDependencies("Assets/Scenes/Menu.unity")), "or else they are only known while their Track or Arena is loaded");
        }
    }
}
