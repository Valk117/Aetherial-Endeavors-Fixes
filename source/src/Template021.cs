using System.Collections.Generic;
using NodeCanvas.Framework;
using SideLoader;

namespace AetherialInjected
{
    public static class Dialogue021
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
    public static class Support
    {
        public static Connection ConnectTrainer(Graph graph, Node first, Node next, int a, int b, SL_SkillTree tree) { return null; }
    }
}
namespace NodeCanvas.Framework
{
    public class Graph { }
    public class Node { public List<Connection> outConnections { get { return null; } } }
    public class Connection { public Node sourceNode { get { return null; } } public Node targetNode { get { return null; } } }
}
namespace SideLoader { public class SL_SkillTree { } }
