using DatabaseAgent;

namespace DatabaseAgent
{
    class Program
    {
        static async Task Main(string[] args)
        {
            Console.WriteLine("DatabaseAgent Simple UI");
            Console.WriteLine("=====================\n");

            try
            {
                Console.WriteLine("Skapar agent...");
                var agent = DatabaseAgentFactory.CreateAgentWithOpenAI();
                Console.WriteLine("Agent skapad!");
            
                // Show workspace information
                Console.WriteLine("Workspace skapad!");
                Console.WriteLine($"   Plats: {Path.Combine(Environment.CurrentDirectory, "..", "..", "..", "AgentWorkspaces")}");
            
                Console.WriteLine("Startar UI...");
                var ui = new SimpleUI(agent);
                await ui.RunAsync();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Fel vid start: {ex.Message}");
                Console.WriteLine($"\nDetaljer: {ex}");
                Console.WriteLine("\nKontrollera att din API-nyckel är korrekt i appsettings.json");
                Console.WriteLine("Press any key to exit...");
                Console.ReadKey();
            }
        }
    }
}