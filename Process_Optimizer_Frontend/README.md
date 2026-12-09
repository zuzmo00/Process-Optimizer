# Process Optimizer - Frontend

A modern, object-oriented BPMN 2.0 flowchart and process modeling web application built with **React**, **TypeScript**, **Vite**, and **bpmn-js**.

This frontend enables users to model business and operational workflows, assign custom execution metrics (**Time** and **Price**) to individual tasks, configure branch decision logic (**XOR**, **NOR**, **AND**, **OR**), and export a clean directed acyclic graph (DAG) structure formatted specifically for optimization backends.

---

## 🚀 Quickstart Guide

Follow these steps to initialize and run the project locally.

### 1. Prerequisites

Ensure you have the following installed on your machine:
- **Node.js** (tested with v24): [Download Node.js](https://nodejs.org/)
- **npm** (comes bundled with Node.js)

### 2. Navigate to the Frontend Directory

Open your terminal and make sure you are in the `Process_Optimizer_Frontend` directory:

```bash
cd Process_Optimizer_Frontend
```

### 3. Install Dependencies

Install all required packages (including `bpmn-js`, `bpmn-js-properties-panel`, and `@bpmn-io/properties-panel`):

```bash
npm install
```

### 4. Connect to the API

Start the [backend](../Process_Optimizer_Backend/README.md) in a separate terminal from the repository root.

```bash
dotnet run --project Process_Optimizer_Backend/ProjectOptimizerAPI --launch-profile http
```

Vite forwards `/api` to `http://localhost:5212`. To change the target, set `API_TARGET` in the frontend's local `.env` and restart Vite. When deploying the static build, route `/api` to the backend on the same origin.

### 5. Start the Development Server

Launch the Vite local development server:

```bash
npm run dev
```

Once running, Vite will display the local URL in your terminal (typically `http://localhost:5173`). Open this URL in your web browser to start using the modeler.

---

## Working with the API

Use **Sign in → Create account** to register, then open a project or choose **New project**. A new project keeps the current drawing in the editor. Click **Save diagram** to replace the server's starter diagram. Each save replaces the previous version. **Analyze** and **Download BPMN** use the last saved diagram.

**Save diagram** preserves the BPMN layout and writes numeric `po:duration` and `po:cost` alongside the editor values. Enter a plain number in project units, a duration such as `2h 30m`, or a price in the project's currency such as `25 EUR`. **Save as JSON** sends the graph below and reloads the generated layout. Extensions outside that format are lost. Use BPMN gateways to define the actual split logic.

Requests use the paths below with the `/api` prefix. The JWT is stored in sessionStorage and sent as a Bearer token on protected requests. Sign out clears it. The client reads JSON results from `data`, displays validation errors from `errors` or `message`, and handles HTTP 204 and file responses separately.

| Method | Path | Request data |
| --- | --- | --- |
| POST | /auth/register | displayName (2–100), email, password (15–128) |
| POST | /auth/login | email, password |
| GET | /auth/me | Current session |
| GET, POST | /projects | List or create with name, description, timeUnit, currency |
| GET, PUT, DELETE | /projects/{id} | PUT replaces settings. Name up to 100 characters, description up to 1000 or null, Minutes/Hours/Days/Weeks, three uppercase currency letters |
| GET, PUT | /projects/{id}/diagram | PUT accepts `{ "bpmnXml": "…" }` |
| PUT | /projects/{id}/diagram/json | states, branches |
| GET | /projects/{id}/diagram/file | Raw BPMN download |
| GET | /projects/{id}/scenario-count | Scenario count |
| GET | /projects/{id}/scenarios | Up to 1000 scenarios |
| GET | /projects/{id}/scenarios/{index} | Zero-based index |
| GET | /projects/{id}/resource-limits | basis=Planned or Pessimistic |
| GET | /projects/{id}/matrix | Dependency matrix |
| GET | /projects/{id}/optimization | objective=Time or Cost |

## 🛠 Available Scripts

In the project directory, you can run:

| Command | Description |
| :--- | :--- |
| `npm run dev` | Starts the Vite development server with Hot Module Replacement (HMR). |
| `npm run build` | Compiles TypeScript and builds the production-ready application into `dist/`. |
| `npm run preview` | Locally serves the production build for verification. |
| `npm run lint` | Runs the Oxlint static analysis tool across the codebase. |

---

## 📁 Project Architecture

The codebase is organized following Object-Oriented and modular design patterns:

```
src/
├── components/                  # React UI Presentation Layer
│   ├── BpmnCanvas.tsx           # BPMN canvas & properties panel lifecycle container
│   ├── HeaderBar.tsx            # Account and project actions
│   ├── Forms.tsx                # Authentication and project settings
│   ├── Analysis.tsx             # Scenarios, limits, matrix and optimization
│   └── JsonPreviewModal.tsx     # Modal displaying the exported JSON graph & copy tool
├── models/                      # Domain Models & Schemas
│   ├── ProcessTypes.ts          # TypeScript interfaces (StateNode, Branch, ProcessExportData)
│   └── customModdle.ts          # BPMN Moddle extension schema (time, price, branchType)
├── properties-panel/            # Custom BPMN Properties Panel Extension
│   ├── entries/                 # Individual field editors
│   │   ├── TimeEntry.ts         # Duration input field (e.g. 15m, 2h)
│   │   ├── PriceEntry.ts        # Cost input field (e.g. $50, 100 EUR)
│   │   └── BranchTypeEntry.ts   # Dropdown for branch semantics (XOR, NOR, AND, OR, sequence)
│   ├── CustomPropertiesProvider.ts # OOP Provider class managing panel entries and groups
│   └── index.ts                 # Module bundle for diagram-js injection
├── services/                    # Business Logic & Process Services
│   ├── api.ts                   # HTTP client and session handling
│   ├── diagramXml.ts            # BPMN metric conversion
│   └── ProcessExporter.ts       # OOP Service class extracting DAG dependencies & branch types
├── constants/                   # Static Configuration & Templates
│   └── initialDiagramXml.ts     # Default starter BPMN 2.0 diagram
├── App.tsx                      # Main application orchestrator
├── App.css                      # Application styling
├── declarations.d.ts            # Type declarations for third-party libraries
├── index.css                    # Base styling and color themes
└── main.tsx                     # React application entry point
```

---

## 💡 How It Works

### 1. Diagram Modeling
- The main whiteboard allows you to create, drag, connect, and delete BPMN elements (Start Events, Tasks, Gateways, End Events).
- Select any element on the canvas to open its properties in the panel on the right.

### 2. Custom Metrics (Time & Price)
- Click on any activity/task to reveal the **Properties** group in the panel.
- Enter the estimated **Time** (e.g. `30m`, `2h`) and **Price** (e.g. `100 EUR`, `$50`).
- Values are bound to custom Moddle attributes (`optimizer:time`, `optimizer:price`) supporting undo/redo.

### 3. Branching Logic (XOR, NOR, etc.)
- When clicking on any arrow (Sequence Flow) connecting elements, the properties panel allows you to configure its **Branch Type**:
  - `xor`: Exclusive alternative path.
  - `nor`: Default / fallback path taken when no other conditions are satisfied.
  - `and`: Parallel simultaneous execution.
  - `or`: Inclusive path.
  - `sequence`: Standard unconditioned progression.

### 4. Backend Export Format
Clicking **Preview JSON** in the top navigation bar extracts a clean graph payload ready to be sent to your optimization backend:

```json
{
  "states": [
    {
      "id": "StartEvent_1",
      "name": "Start",
      "type": "bpmn:StartEvent",
      "time": "",
      "price": "",
      "Depends_on": [],
      "Connects_to": ["Activity_1"]
    },
    {
      "id": "Activity_1",
      "name": "Sample Task",
      "type": "bpmn:Task",
      "time": "15m",
      "price": "25 EUR",
      "Depends_on": ["StartEvent_1"],
      "Connects_to": ["EndEvent_1"]
    },
    {
      "id": "EndEvent_1",
      "name": "End",
      "type": "bpmn:EndEvent",
      "time": "",
      "price": "",
      "Depends_on": ["Activity_1"],
      "Connects_to": []
    }
  ],
  "branches": [
    {
      "id": "Flow_1",
      "name": "",
      "source": "StartEvent_1",
      "target": "Activity_1",
      "type": "sequence",
      "condition": null
    },
    {
      "id": "Flow_2",
      "name": "",
      "source": "Activity_1",
      "target": "EndEvent_1",
      "type": "sequence",
      "condition": null
    }
  ]
}
```
