using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Bumpolino.Tests
{
    /// <summary>What the ground and the Roof above a road are made of.</summary>
    public class GroundLookTests
    {
        [Test]
        public void The_ground_has_a_texture_and_a_shader_that_works([Values("Grass", "Asphalt", "Paving", "Roof", "Sand", "Desert Road", "Beach Sand", "Beach Road", "Mountain Meadow", "Mountain Above Tunnel")] string name)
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
