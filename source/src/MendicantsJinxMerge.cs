using System;
using System.IO;
using System.Linq;
using System.Xml;

namespace AetherialEndeavorsFixes
{
    // Pure data transformation. The source definitions are read from installed mods.
    internal static class MendicantsJinxMerge
    {
        internal static XmlDocument Read(string xml)
        {
            var doc = new XmlDocument { XmlResolver = null };
            using (var reader = XmlReader.Create(new StringReader(xml), new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null }))
                doc.Load(reader);
            return doc;
        }
        static XmlElement One(XmlNode parent, string xpath)
        {
            var nodes = parent.SelectNodes(xpath);
            if (nodes.Count != 1) throw new InvalidOperationException("Expected exactly one Jinx node: " + xpath);
            return (XmlElement)nodes[0];
        }
        static void Append(XmlDocument doc, XmlNode parent, XmlNode source)
        { parent.AppendChild(doc.ImportNode(source, true)); }
        internal static string Build(string mendicants, string npc, string classfixes)
        {
            var m = Read(mendicants); var n = Read(npc); var c = Read(classfixes);
            foreach (var d in new[] { m, n, c })
                if (d.DocumentElement.Name != "SL_AttackSkill" || One(d.DocumentElement, "Target_ItemID").InnerText != "8201000")
                    throw new InvalidOperationException("Unexpected skill definition.");
            if (One(c.DocumentElement, "EffectBehaviour").InnerText != "Destroy")
                throw new InvalidOperationException("Unexpected Classfixes Jinx behavior.");
            var root = c.DocumentElement;
            var groups = One(root, "EffectTransforms");
            var normal = One(groups, "SL_EffectTransform[TransformName='NormalEffects']");
            var projectile = One(groups, "SL_EffectTransform[TransformName='Effects']/Effects/SL_Effect[BaseProjectile='JinxProjectile']/ProjectileEffects");
            var ki = One(m.DocumentElement, "EffectTransforms/SL_EffectTransform[TransformName='Effects']/Effects/SL_Effect[BaseProjectile='JinxProjectile']/ProjectileEffects/SL_EffectTransform[TransformName='HitEffectsKi']");
            var cost = One(m.DocumentElement, "EffectTransforms/SL_EffectTransform[TransformName='NormalKiCost']");
            var blood = One(n.DocumentElement, "EffectTransforms/SL_EffectTransform[TransformName='Effects']");
            if (root.SelectNodes(".//TransformName[text()='HitEffectsKi' or text()='NormalKiCost' or text()='NormalAetherialKiCost' or text()='NormalAetherialBloodSpearJinx' or text()='NormalAetherialKiJinx']").Count != 0)
                throw new InvalidOperationException("Compatibility effects already present in input.");
            // Classfixes uses a direct effect outside its decay sigil and a projectile inside it.
            // Add Ki damage to both mutually exclusive paths, without another hex or projectile.
            // Effects are registered by their own group's name and conditions. A child
            // named HitEffectsKi would be a hit effect, not a normal cast effect.
            var directKi = (XmlElement)c.ImportNode(ki, true);
            One(directKi, "TransformName").InnerText = "NormalAetherialKiJinx";
            var directConditions = One(directKi, "EffectConditions");
            foreach (XmlNode condition in One(normal, "EffectConditions").ChildNodes)
                if (condition is XmlElement) Append(c, directConditions, condition);
            groups.AppendChild(directKi);
            Append(c, projectile, ki);
            var ownerCost = (XmlElement)c.ImportNode(cost, true);
            One(ownerCost, "TransformName").InnerText = "NormalAetherialKiCost";
            One(ownerCost, "EffectConditions/SL_EffectCondition/CheckOwner").InnerText = "true";
            groups.AppendChild(ownerCost);
            var addition = (XmlElement)c.ImportNode(blood, true);
            One(addition, "TransformName").InnerText = "NormalAetherialBloodSpearJinx";
            groups.AppendChild(addition);
            return c.OuterXml;
        }
    }
}
