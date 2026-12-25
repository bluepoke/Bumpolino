using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Bumpolino.Tests
{
    /// <summary>What grass and asphalt are made of.</summary>
    public class GroundLookTests
    {
        [Test]
        public void Grass_and_asphalt_have_a_texture_and_a_shader_that_works([Values("Grass", "Asphalt")] string name)
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>($"Assets/Materials/{name}.mat");
            Assert.That(material.GetTexture("_BaseMap"), Is.Not.Null);
            Assert.That(material.GetTexture("_BumpMap"), Is.Not.Null);
            Assert.That(ShaderUtil.ShaderHasError(material.shader), Is.False);
        }

        [Test]
        public void Every_texture_is_in_the_licence_list()
        {
            var textures = Directory.GetFiles("Assets/Textures").Where(file => !file.EndsWith(".meta")).Select(Path.GetFileNameWithoutExtension).ToArray();
            Assert.That(textures, Is.Not.Empty);
            var list = File.ReadAllText("LICENSES.md");
            foreach (var texture in textures) Assert.That(list, Does.Contain(texture));
        }
    }
}
