using System.Collections.Generic;
using AetherialContracts.NodeCanvas.Framework;
using AetherialContracts.SideLoader;


namespace AetherialInjected
{
    internal static class Dialogue021
    {
        public static Connection ConnectTrainer(Graph graph, Node first, Node next, int a, int b, SL_SkillTree tree)
        {
            if (tree != null)
            {
                // The cloned trainer template can already contain this route.
                // Reuse only that exact connection; unexpected routes still go
                // through the existing setup and its normal error reporting.
                foreach (var connection in first.outConnections)
                    if (connection != null && connection.sourceNode == first && connection.targetNode == next)
                        return connection;
            }
            return Support.ConnectTrainer(graph, first, next, a, b, tree);
        }
    }
}
