// Copyright (c) Microsoft. All rights reserved.

// This application demonstrates A2A (Agent-to-Agent) handoff between two Foundry agents
// using the Microsoft Agent Framework. It connects to existing agents deployed in 
// Microsoft Foundry (formerly Azure AI Foundry) and orchestrates handoffs between them.

using Azure.AI.Projects;
using Azure.Identity;
using Microsoft.Agents.AI;
using Microsoft.Agents.AI.Workflows;
using Microsoft.Extensions.AI;

namespace MultiAgentA2AHandoff;

#pragma warning disable CA2252 // Preview features
public static class Program
{
    private static async Task Main()
    {
        // Configuration - Read from environment variables
        var foundryEndpoint = Environment.GetEnvironmentVariable("FOUNDRY_PROJECT_ENDPOINT") 
            ?? throw new InvalidOperationException("FOUNDRY_PROJECT_ENDPOINT environment variable is not set.");
        var deployment = Environment.GetEnvironmentVariable("FOUNDRY_MODEL_DEPLOYMENT") 
            ?? throw new InvalidOperationException("FOUNDRY_MODEL_DEPLOYMENT environment variable is not set.");
        
        // Optional: Agent IDs if using pre-existing agents
        var agent1Id = Environment.GetEnvironmentVariable("AGENT1_ID");
        var agent2Id = Environment.GetEnvironmentVariable("AGENT2_ID");

        Console.WriteLine("=== Multi-Agent A2A Handoff Demo ===");
        Console.WriteLine($"Foundry Endpoint: {foundryEndpoint}");
        Console.WriteLine($"Model Deployment: {deployment}");
        Console.WriteLine();

        // Create AIProjectClient for Microsoft Foundry
        var aiProjectClient = new AIProjectClient(new Uri(foundryEndpoint), new DefaultAzureCredential());
        
        AIAgent? agent1 = null;
        AIAgent? agent2 = null;

        try
        {
            // Create or retrieve the first agent (Product Support Agent)
            if (!string.IsNullOrEmpty(agent1Id))
            {
                Console.WriteLine($"Using existing Agent 1 with ID: {agent1Id}");
                agent1 = await aiProjectClient.GetAIAgentAsync(agent1Id);
            }
            else
            {
                Console.WriteLine("Creating Agent 1: Product Support Agent");
                agent1 = await CreateProductSupportAgentAsync(aiProjectClient, deployment);
            }

            // Create or retrieve the second agent (Technical Expert Agent)
            if (!string.IsNullOrEmpty(agent2Id))
            {
                Console.WriteLine($"Using existing Agent 2 with ID: {agent2Id}");
                agent2 = await aiProjectClient.GetAIAgentAsync(agent2Id);
            }
            else
            {
                Console.WriteLine("Creating Agent 2: Technical Expert Agent");
                agent2 = await CreateTechnicalExpertAgentAsync(aiProjectClient, deployment);
            }

            Console.WriteLine();
            Console.WriteLine("=== Agents Ready ===");
            Console.WriteLine($"Agent 1: {agent1.Name} (ID: {agent1.Id})");
            Console.WriteLine($"Agent 2: {agent2.Name} (ID: {agent2.Id})");
            Console.WriteLine();

            // Build the handoff workflow using Agent Framework
            Console.WriteLine("Building A2A handoff workflow...");
            var workflow = AgentWorkflowBuilder.CreateHandoffBuilderWith(agent1)
                .WithHandoff(agent1, agent2, "Transfer to technical expert for complex technical issues")
                .WithHandoff(agent2, agent1, "Transfer back to product support for general questions")
                .Build();

            Console.WriteLine("Workflow created successfully!");
            Console.WriteLine();

            // Run the workflow with a sample query
            Console.WriteLine("=== Starting Conversation ===");
            await RunConversationAsync(workflow);

            Console.WriteLine();
            Console.WriteLine("=== Conversation Complete ===");
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"Error: {ex.Message}");
            Console.Error.WriteLine($"Stack Trace: {ex.StackTrace}");
            throw;
        }
        finally
        {
            // Cleanup - delete created agents if they were created by this app
            await CleanupAgentsAsync(aiProjectClient, agent1, agent2, agent1Id, agent2Id);
        }
    }

    private static async Task<ChatClientAgent> CreateProductSupportAgentAsync(
        AIProjectClient aiProjectClient,
        string model)
    {
        var agent = await aiProjectClient.CreateAIAgentAsync(
            model: model,
            name: "ProductSupportAgent",
            instructions: @"You are a Product Support Agent for a software company. Your role is to:

1. Answer general product questions about features, pricing, and usage
2. Help customers with basic troubleshooting
3. IMPORTANT: If the customer's issue requires deep technical knowledge or debugging, 
   HANDOFF to the Technical Expert Agent using the handoff function
4. Be friendly, professional, and concise

When you determine a technical handoff is needed, explain briefly why before making the handoff."
        );

        return agent;
    }

    private static async Task<ChatClientAgent> CreateTechnicalExpertAgentAsync(
        AIProjectClient aiProjectClient,
        string model)
    {
        var agent = await aiProjectClient.CreateAIAgentAsync(
            model: model,
            name: "TechnicalExpertAgent",
            instructions: @"You are a Technical Expert Agent specializing in deep technical support. Your role is to:

1. Handle complex technical issues, debugging, and system architecture questions
2. Provide detailed technical explanations with code examples when needed
3. IMPORTANT: If the customer's question is more general or about product features rather than technical, 
   HANDOFF back to the Product Support Agent
4. Be precise, thorough, and technical

When you determine a handoff back to product support is needed, explain briefly why."
        );

        return agent;
    }

    private static async Task RunConversationAsync(Workflow workflow)
    {
        // Sample conversation that triggers A2A handoff
        var queries = new[]
        {
            "What are the main features of your product?",
            "I'm getting a null reference exception when calling the API endpoint /users/profile. Can you help me debug this?",
            "What's your pricing for the enterprise plan?"
        };

        List<ChatMessage> messages = [];

        foreach (var query in queries)
        {
            Console.WriteLine($"User: {query}");
            Console.WriteLine();

            // Add user message
            messages.Add(new ChatMessage(ChatRole.User, query));

            // Execute the workflow
            await using StreamingRun run = await InProcessExecution.StreamAsync(workflow, messages);
            
            // Send turn token to trigger agents
            await run.TrySendMessageAsync(new TurnToken(emitEvents: true));

            // Stream the results
            await foreach (WorkflowEvent evt in run.WatchStreamAsync())
            {
                // Display events
                if (evt is ExecutorCompletedEvent completedEvent)
                {
                    Console.WriteLine($"[{completedEvent.ExecutorId}] Completed");
                    if (completedEvent.Data != null)
                    {
                        Console.WriteLine($"  Result: {completedEvent.Data}");
                    }
                }
                else if (evt is ExecutorInvokedEvent invokedEvent)
                {
                    Console.WriteLine($"[{invokedEvent.ExecutorId}] Invoked");
                }
                else if (evt is WorkflowOutputEvent outputEvent)
                {
                    Console.WriteLine($"[Workflow Output] {outputEvent.Data}");
                }
            }

            Console.WriteLine();
            Console.WriteLine("---");
            Console.WriteLine();
        }
    }

    private static async Task CleanupAgentsAsync(
        AIProjectClient aiProjectClient,
        AIAgent? agent1,
        AIAgent? agent2,
        string? agent1Id,
        string? agent2Id)
    {
        Console.WriteLine("🧹 Cleaning up agents...");
        try
        {
            // Only delete agents that were created by this application
            // (i.e., those without pre-existing IDs)
            if (agent1 != null && string.IsNullOrEmpty(agent1Id))
            {
                await aiProjectClient.Agents.DeleteAgentAsync(agent1.Id);
                Console.WriteLine($"Deleted Agent 1: {agent1.Name}");
            }

            if (agent2 != null && string.IsNullOrEmpty(agent2Id))
            {
                await aiProjectClient.Agents.DeleteAgentAsync(agent2.Id);
                Console.WriteLine($"Deleted Agent 2: {agent2.Name}");
            }

            Console.WriteLine("✅ Cleanup completed successfully.");
        }
        catch (Exception e)
        {
            Console.WriteLine($"Cleanup failed: {e.Message}");
        }
    }
}
