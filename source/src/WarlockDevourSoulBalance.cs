using System.IO;
using System.Text;
using System.Xml;

namespace ValCoopCompatibility
{
    internal static class WarlockDevourSoulBalance
    {
        const string SchemaInstance = "http://www.w3.org/2001/XMLSchema-instance";
        const string PreviousBalance = "5799a2d80ee624e7bfff5d757ec909747294934f049942ab1aecb8cc37fab8cc";
        const string PreviousFrayedRefund = "14eea03d32168d09fa449de788c123307995e17157b92037aae7bf8e47246dcc";
        internal const string PreviousCappedRefund = "0aa91db9334d03b220a6090745a5a7f8c1a6f2e885a1437a3a00c749bc63c0d8";
        const string DamageTooltip = "Deals 45 Decay damage. Deals 75 to Frayed targets, or 150 if your Aura of Despair is active. ";
        const string FrayedKillTooltip = "Killing a Frayed enemy with this skill refunds half the mana spent on the cast, up to 20 mana.";

        internal static byte[] RepairSkill(byte[] input)
        {
            var inputHash = RepairEngine.Hash(input);
            var doc = new XmlDocument { XmlResolver = null };
            using (var stream = new MemoryStream(input))
            using (var reader = XmlReader.Create(stream, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null }))
                doc.Load(reader);

            XmlNode skill = doc.DocumentElement;
            skill["Description"].InnerText = DamageTooltip + FrayedKillTooltip;
            XmlNode hit = skill.SelectSingleNode("EffectTransforms/SL_EffectTransform[TransformName='Effects']/Effects/SL_Effect/BlastEffects/SL_EffectTransform");
            if (inputHash == PreviousFrayedRefund || inputHash == PreviousBalance || inputHash == PreviousCappedRefund)
            {
                UpdateDamageTier(hit, "AEF_DevourSoulBaseNormal", "20", "45");
                UpdateDamageTier(hit, "AEF_DevourSoulFrayedNormal", "60", "75");
                UpdateDamageTier(hit, "AEF_DevourSoulAuraNormal", "120", "150");
            }
            else
            {
                DefineDamageTiers(hit);
            }

            var settings = new XmlWriterSettings { Encoding = new UTF8Encoding(false), Indent = true, NewLineChars = "\r\n" };
            using (var output = new MemoryStream())
            {
                using (var writer = XmlWriter.Create(output, settings)) doc.Save(writer);
                return output.ToArray();
            }
        }

        static void UpdateDamageTier(XmlNode hit, string name, string oldAmount, string amount)
        {
            var nodes = hit.SelectNodes("ChildEffects/SL_EffectTransform[TransformName='" + name + "']/Effects/SL_Effect/Damage/SL_Damage/Damage");
            AssemblyRepairs.Require(nodes.Count == 1 && nodes[0].InnerText == oldAmount, "Unexpected Devour Soul damage tier: " + name);
            nodes[0].InnerText = amount;
        }

        static void DefineDamageTiers(XmlNode hit)
        {
            XmlNode damage = hit["Effects"].FirstChild;
            XmlNode frayedReward = hit["ChildEffects"].FirstChild;
            hit["Effects"].RemoveChild(damage);
            frayedReward["Effects"].RemoveChild(frayedReward["Effects"].FirstChild);

            // Retain the returning projectiles and remove their legacy AI execution value.
            hit.SelectSingleNode("Effects/SL_Effect/ProjectileEffects/SL_EffectTransform/Effects/SL_Effect/AffectQuantityAI").InnerText = "0";
            XmlNode mana = frayedReward.SelectSingleNode("Effects/SL_Effect/ProjectileEffects/SL_EffectTransform/Effects/SL_Effect[AffectType]");
            mana.ParentNode.RemoveChild(mana);

            // Exactly one Decay hit per target, so flat mitigation is applied once.
            // Outward recognizes effects on child objects whose name contains Normal.
            AddDamageTier(hit, frayedReward, damage, "AEF_DevourSoulBaseNormal", "45", true, null);
            AddDamageTier(hit, frayedReward, damage, "AEF_DevourSoulFrayedNormal", "75", false, true);
            AddDamageTier(hit, frayedReward, damage, "AEF_DevourSoulAuraNormal", "150", false, false);
        }

        static void AddDamageTier(XmlNode hit, XmlNode frayedReward, XmlNode damage, string name, string amount, bool invertFrayed, bool? invertAura)
        {
            var tier = frayedReward.CloneNode(true);
            tier["TransformName"].InnerText = name;
            tier["Effects"].RemoveAll();
            var tierDamage = damage.CloneNode(true);
            tierDamage.SelectSingleNode("Damage/SL_Damage/Damage").InnerText = amount;
            tier["Effects"].AppendChild(tierDamage);

            var conditions = tier["EffectConditions"];
            var frayed = conditions.FirstChild;
            AssemblyRepairs.Require(frayed.Attributes["type", SchemaInstance].Value == "SL_HasStatusEffectEffectCondition", "Unexpected Devour Soul condition.");
            frayed["Invert"].InnerText = invertFrayed ? "true" : "false";
            if (invertAura.HasValue)
            {
                var aura = frayed.CloneNode(true);
                aura["Invert"].InnerText = invertAura.Value ? "true" : "false";
                aura["CheckOwner"].InnerText = "true";
                aura["SelectorValue"].InnerText = "DespairAura";
                conditions.AppendChild(aura);
            }
            hit["ChildEffects"].InsertBefore(tier, frayedReward);
        }
    }
}
