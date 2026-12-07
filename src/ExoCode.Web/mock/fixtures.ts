import type { FileStatus, Thread, ThreadComment } from "../src/api/types";

export interface FixtureFile {
  path: string;
  oldPath?: string;
  status: FileStatus;
  binary?: boolean;
  base?: string;
  head?: string;
}

const createHandlerBase = `using Contoso.Manifests.Domain;

namespace Contoso.Manifests.Handlers;

public class CreateOrderHandler(IOrderRepository repository)
{
    public async Task Handle(CreateOrder command)
    {
        var order = new Order(command.OrderId, command.CrewId);
        await repository.Save(order);
    }
}
`;

const createHandlerHead = `using Contoso.Manifests.Domain;
using Microsoft.Extensions.Logging;

namespace Contoso.Manifests.Handlers;

public class CreateOrderHandler(IOrderRepository repository, ILogger<CreateOrderHandler> logger)
{
    public async Task Handle(CreateOrder command, CancellationToken cancellationToken)
    {
        if (await repository.Exists(command.OrderId, cancellationToken))
        {
            logger.LogInformation("Order {OrderId} already exists", command.OrderId);
            return;
        }

        var order = new Order(command.OrderId, command.CrewId);
        await repository.Save(order, cancellationToken);
    }
}
`;

const cancelHandler = `namespace Contoso.Manifests.Handlers;

public class CancelOrderHandler(IOrderRepository repository)
{
    public async Task Handle(CancelOrder command, CancellationToken cancellationToken)
    {
        var order = await repository.Load(command.OrderId, cancellationToken);
        order.Cancel(command.Reason);
        await repository.Save(order, cancellationToken);
    }
}
`;

const legacyHandler = `namespace Contoso.Manifests.Legacy;

[Obsolete("Use CreateOrderHandler")]
public class OldHandler
{
    public void Run() => throw new NotSupportedException();
}
`;

const orderService = `namespace Contoso.Manifests;

public class OrderService(IOrderRepository repository)
{
    public Task<Order> Get(Guid id) => repository.Load(id, CancellationToken.None);

    public Task<IReadOnlyList<Order>> ListOpen() => repository.ListOpen();
}
`;

const orderServiceRenamed = orderService.replace("ListOpen() => repository.ListOpen()", "ListOpen() => repository.ListOpen(CancellationToken.None)");

const pageBase = `export function greet(name: string): string {
  return "Hello " + name;
}
`;

const pageHead = `export function greet(name: string, excited = false): string {
  const message = \`Hello \${name}\`;
  return excited ? message + "!" : message;
}
`;

const bigJson = (rows: number, label: string) =>
  ["[", ...Array.from({ length: rows }, (_, i) => `  { "id": ${i}, "label": "${label} ${i}" },`), "  {}", "]", ""].join("\n");

export const largeBase = bigJson(5200, "row");

/** A long C# file with a change every 25 lines, below the large file limit, for the many threads stress case. */
const bigMapper = (version: "base" | "head") =>
  [
    "namespace Contoso.Manifests.Mapping;",
    "",
    "public static class BigMapper",
    "{",
    ...Array.from({ length: 3000 }, (_, i) =>
      version === "head" && i % 25 === 0
        ? `    public static int Map${i}(int value) => checked(value * ${i + 1}); // changed`
        : `    public static int Map${i}(int value) => value * ${i + 1};`,
    ),
    "}",
    "",
  ].join("\n");

export const bigMapperBase = bigMapper("base");
export const bigMapperHead = bigMapper("head");
export const largeHead = bigJson(5300, "item");

export const changedFiles: FixtureFile[] = [
  { path: "src/Manifests/Handlers/CreateOrderHandler.cs", status: "modified", base: createHandlerBase, head: createHandlerHead },
  { path: "src/Manifests/Handlers/CancelOrderHandler.cs", status: "added", head: cancelHandler },
  { path: "src/Manifests/Legacy/OldHandler.cs", status: "deleted", base: legacyHandler },
  { path: "src/Manifests/OrderService.cs", oldPath: "src/Manifests/OrderManager.cs", status: "renamed", base: orderService, head: orderServiceRenamed },
  { path: "web/src/greet.ts", status: "modified", base: pageBase, head: pageHead },
  { path: "docs/images/logo.png", status: "added", binary: true },
  { path: "data/seed.json", status: "modified", base: largeBase, head: largeHead },
  { path: "src/Manifests/Mapping/BigMapper.cs", status: "modified", base: bigMapperBase, head: bigMapperHead },
];

export const unchangedFiles: Record<string, string> = {
  "README.md": "# Manifests\n\nOrder handling service.\n\n```powershell\ndotnet test\n```\n",
  "docs/guide.md":
    "# Guide\n\nThe order service takes an order from the web page, checks it against the stock that the warehouse reports, and then tells the customer by email whether the order was accepted, was held for a check by a person, or was refused.\n\n- A held order waits for at most two working days; after that the service refuses it and tells the customer why, with a link to place the order again.\n- A refused order is never retried.\n\n| Setting | Meaning |\n| --- | --- |\n| `Orders:HoldDays` | How many working days a held order waits before the service refuses it |\n",
  "src/Program.cs": 'var builder = WebApplication.CreateBuilder(args);\nvar app = builder.Build();\napp.MapGet("/", () => "Manifests");\napp.Run();\n',
  "src/Manifests/Domain/Order.cs": "namespace Contoso.Manifests.Domain;\n\npublic record Order(Guid Id, Guid CrewId)\n{\n    public void Cancel(string reason) { }\n}\n",
  "web/package.json": '{\n  "name": "orders-web",\n  "private": true\n}\n',
  "Dockerfile": "FROM mcr.microsoft.com/dotnet/aspnet:10.0\nCOPY . /app\nENTRYPOINT [\"dotnet\", \"/app/Manifests.dll\"]\n",
  ".editorconfig": "root = true\n\n[*]\nindent_style = space\n",
};

const at = (minutesAgo: number) => new Date(Date.now() - minutesAgo * 60_000).toISOString();

/** ExoCode threads the mock review starts with: one outdated and one resolved. */
export function seedThreads(head: string): Thread[] {
  const earlier = "3c9d0e1f2a3b4c5d6e7f8091a2b3c4d5e6f70812";
  return [
    {
      id: "t_0a1b2c3d4e",
      source: "exocode",
      file: "src/Manifests/Handlers/CreateOrderHandler.cs",
      side: "head",
      startLine: null,
      endLine: null,
      anchor: {
        commit: earlier,
        file: "src/Manifests/Handlers/CreateOrderHandler.cs",
        startLine: 7,
        endLine: 8,
        code: "    public async Task Handle(CreateOrder command)\n    {",
      },
      outdated: true,
      resolved: false,
      comments: [
        comment("c_0a1b2c3d41", "developer", "Pass a `CancellationToken` through to the repository.", earlier, at(90)),
        comment("c_0a1b2c3d42", "agent", "Added the token to `Handle` and to both repository calls.", head, at(80)),
      ],
    },
    {
      id: "t_1b2c3d4e5f",
      source: "exocode",
      file: "src/Manifests/Handlers/CancelOrderHandler.cs",
      side: "head",
      startLine: 8,
      endLine: 8,
      anchor: {
        commit: head,
        file: "src/Manifests/Handlers/CancelOrderHandler.cs",
        startLine: 8,
        endLine: 8,
        code: "        order.Cancel(command.Reason);",
      },
      outdated: false,
      resolved: true,
      comments: [
        comment("c_1b2c3d4e51", "developer", "What happens when the order is already cancelled?", head, at(70)),
        comment("c_1b2c3d4e52", "agent", "`Cancel` is idempotent; a second call is a no-op. Resolving.", head, at(60)),
      ],
    },
  ];
}

function comment(id: string, kind: "developer" | "agent", body: string, commit: string, createdAt: string): ThreadComment {
  return { id, author: { kind, name: kind === "developer" ? "You" : "Agent" }, body, state: "sent", commit, createdAt, updatedAt: createdAt };
}
