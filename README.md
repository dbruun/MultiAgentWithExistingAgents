# Multi-Agent A2A Handoff with Microsoft Agent Framework

This .NET console application demonstrates Agent-to-Agent (A2A) handoff between two agents using the **Microsoft Agent Framework** and **Microsoft Foundry** (formerly Azure AI Foundry). The application creates a workflow where agents can transfer conversations to each other based on the complexity and nature of user queries.

## Features

- **A2A Handoff Pattern**: Seamless handoff between Product Support Agent and Technical Expert Agent
- **Microsoft Agent Framework**: Uses the latest Agent Framework workflows for orchestration
- **Microsoft Foundry Integration**: Connects to existing Foundry model deployments
- **Azure Authentication**: Uses `DefaultAzureCredential` for secure authentication
- **Dynamic Agent Creation**: Can create new agents or use existing ones

## Architecture

The application sets up two agents with handoff capabilities:

1. **Product Support Agent**: Handles general product questions and basic troubleshooting
   - Transfers complex technical issues to the Technical Expert Agent
   
2. **Technical Expert Agent**: Handles deep technical debugging and architecture questions
   - Transfers general product questions back to the Product Support Agent

## Prerequisites

### Required Services

1. **Microsoft Foundry Project**: You need an active Microsoft Foundry (formerly Azure AI Foundry) project
   - Get your project endpoint from the Foundry portal
   - Deploy a chat completion model (e.g., GPT-4, GPT-4o, GPT-35-turbo)

2. **Azure Authentication**: Configure one of the following:
   - Azure CLI: Run `az login`
   - Managed Identity: If running in Azure
   - Service Principal: Set environment variables for client credentials
   - Visual Studio: Sign in with your Azure account

### .NET Requirements

- .NET 8.0 or later

## Installation

The required packages are already included in the project:

```xml
<PackageReference Include="Microsoft.Agents.AI.AzureAI" Version="1.0.0-preview.*" />
<PackageReference Include="Microsoft.Agents.AI.Workflows" Version="1.0.0-preview.*" />
<PackageReference Include="Azure.AI.Projects" Version="1.2.0-beta.*" />
<PackageReference Include="Azure.Identity" Version="1.18.0-beta.*" />
<PackageReference Include="Microsoft.Extensions.AI" Version="10.2.0" />
```

**Note**: The `--prerelease` flag is required while Agent Framework is in preview.

## Configuration

Set the following environment variables before running the application:

### Required Environment Variables

```bash
# Windows (PowerShell)
$env:FOUNDRY_PROJECT_ENDPOINT = "https://your-project.api.azureml.ms"
$env:FOUNDRY_MODEL_DEPLOYMENT = "gpt-4"

# Linux/macOS (Bash)
export FOUNDRY_PROJECT_ENDPOINT="https://your-project.api.azureml.ms"
export FOUNDRY_MODEL_DEPLOYMENT="gpt-4"
```

### Optional Environment Variables

If you want to use existing agents instead of creating new ones:

```bash
# Windows (PowerShell)
$env:AGENT1_ID = "your-existing-agent1-id"
$env:AGENT2_ID = "your-existing-agent2-id"

# Linux/macOS (Bash)
export AGENT1_ID="your-existing-agent1-id"
export AGENT2_ID="your-existing-agent2-id"
```

### How to Get Your Configuration Values

1. **Foundry Project Endpoint**:
   - Go to [Microsoft Foundry portal](https://ai.azure.com/)
   - Select your project
   - Navigate to **Settings** → **Project details**
   - Copy the **Project endpoint** (format: `https://<project-name>.api.azureml.ms`)

2. **Model Deployment Name**:
   - In your Foundry project, go to **Deployments**
   - Find your deployed model (e.g., `gpt-4`, `gpt-35-turbo`)
   - Use the exact deployment name

## Running the Application

1. **Ensure you're authenticated with Azure**:
   ```bash
   az login
   ```

2. **Set the environment variables** (see Configuration section above)

3. **Run the application**:
   ```bash
   cd c:\Repos\MultiAgentWithExistingAgents
   dotnet run
   ```

## Sample Output

```
=== Multi-Agent A2A Handoff Demo ===
Foundry Endpoint: https://your-project.api.azureml.ms
Model Deployment: gpt-4

Creating Agent 1: Product Support Agent
Creating Agent 2: Technical Expert Agent

=== Agents Ready ===
Agent 1: ProductSupportAgent (ID: asst_abc123...)
Agent 2: TechnicalExpertAgent (ID: asst_xyz789...)

Building A2A handoff workflow...
Workflow created successfully!

=== Starting Conversation ===
User: What are the main features of your product?

ProductSupportAgent: Our product offers...

---

User: I'm getting a null reference exception when calling the API endpoint /users/profile. Can you help me debug this?

ProductSupportAgent: This appears to be a technical issue requiring debugging...
[HANDOFF] ProductSupportAgent is transferring to another agent...
TechnicalExpertAgent: Let me help you debug this null reference exception...

---

User: What's your pricing for the enterprise plan?

TechnicalExpertAgent: This is a product pricing question...
[HANDOFF] TechnicalExpertAgent is transferring to another agent...
ProductSupportAgent: Our enterprise plan pricing is...

=== Conversation Complete ===

🧹 Cleaning up agents...
✅ Cleanup completed successfully.
```

## Key Concepts

### Agent Framework Workflow

The application uses `AgentWorkflowBuilder` to create a handoff workflow:

```csharp
var workflow = AgentWorkflowBuilder.CreateHandoffBuilderWith(agent1)
    .WithHandoff(agent1, agent2, "Transfer to technical expert for complex technical issues")
    .WithHandoff(agent2, agent1, "Transfer back to product support for general questions")
    .Build();
```

### Handoff Mechanism

- Agents automatically receive handoff functions as tools
- The Agent Framework generates function names like `handoff_to_TechnicalExpertAgent`
- Agents decide when to invoke handoffs based on conversation context
- The workflow routes messages to the appropriate agent after handoff

### Streaming Execution

The application uses streaming execution for real-time responses:

```csharp
await using StreamingRun run = await InProcessExecution.StreamAsync(workflow, messages);
await run.TrySendMessageAsync(new TurnToken(emitEvents: true));
await foreach (WorkflowEvent evt in run.WatchStreamAsync()) { ... }
```

## Customization

### Modifying Agent Instructions

Edit the instructions in `CreateProductSupportAgentAsync()` and `CreateTechnicalExpertAgentAsync()` to customize agent behavior:

```csharp
instructions: @"You are a ... agent. Your role is to:
1. ...
2. ...
3. IMPORTANT: Handoff when..."
```

### Adding More Agents

To add a third agent:

1. Create a new agent creation method (e.g., `CreateBillingAgentAsync`)
2. Add it to the workflow builder:
   ```csharp
   .WithHandoff(agent1, agent3, "Transfer to billing for payment issues")
   .WithHandoff(agent3, agent1, "Transfer back after billing resolved")
   ```

### Using Existing Agents

If you have agents already deployed in Foundry:

1. Get the agent IDs from the Foundry portal
2. Set the `AGENT1_ID` and `AGENT2_ID` environment variables
3. The application will use those agents instead of creating new ones

## Troubleshooting

### Authentication Errors

- Ensure `az login` is executed and you're signed in
- Verify your Azure account has access to the Foundry project
- Check that `DefaultAzureCredential` can find credentials

### Agent Creation Errors

- Verify the `FOUNDRY_PROJECT_ENDPOINT` is correct
- Ensure the `FOUNDRY_MODEL_DEPLOYMENT` exists in your project
- Check that your account has permissions to create agents

### Handoff Not Triggering

- Verify agent instructions clearly indicate when to handoff
- Ensure queries are specific enough to trigger handoff logic
- Check that handoff functions are being registered with agents

## Resources

- [Microsoft Agent Framework GitHub](https://github.com/microsoft/agent-framework)
- [Microsoft Foundry Documentation](https://learn.microsoft.com/azure/ai-studio/)
- [Agent Framework Samples](https://github.com/microsoft/agent-framework/tree/main/dotnet/samples)
- [A2A Protocol Specification](https://github.com/a2aproject/A2A)

## License

This sample is provided as-is under the MIT License.
