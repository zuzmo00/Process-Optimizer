import { useState } from 'react';
import { api, download, type Scenario, type Optimal, type Limits, type Matrix } from '../services/api';

type Result = Scenario[] | Optimal | Limits | Matrix | { count: number };

function ScenarioView({ item }: { item: Scenario }) {
  const names = new Map(item.activities.map(a => [a.bpmnId, a.name || a.bpmnId]));
  return <details open>
    <summary>#{item.index} · {item.totalDuration} {item.timeUnit} · {item.totalCost} {item.currency}</summary>
    <p>Critical path — {item.criticalPath.map(id => names.get(id) || id).join(' → ') || 'None'}</p>
    {item.hasMissingEstimates && <p>Some estimates are missing.</p>}
    <Raw data={item} />
  </details>;
}

function Raw({ data }: { data: unknown }) {
  const [open, setOpen] = useState(false);
  return <details onToggle={e => setOpen(e.currentTarget.open)}>
    <summary>Full data</summary>{open && <pre>{JSON.stringify(data, null, 2)}</pre>}
  </details>;
}

function Results({ result }: { result: Result }) {
  if (Array.isArray(result)) return result.map(item => <ScenarioView key={item.index} item={item} />);
  if ('count' in result) return <h3>Scenarios · {result.count}</h3>;
  if ('scenario' in result) return <>
    <h3>Optimal plan · {result.objective} ({result.solver})</h3>
    <ScenarioView item={result.scenario} />
    <div className="row">
      <button onClick={() => download(new Blob([result.bpmnXml], { type: 'application/xml' }), 'optimal.bpmn')}>Download BPMN</button>
      <button onClick={() => download(new Blob([JSON.stringify(result.process, null, 2)], { type: 'application/json' }), 'optimal.json')}>Download JSON</button>
    </div>
  </>;
  if ('matrix' in result) return <>
    <p>{result.convention} {result.diagonalMeaning}</p>
    <div className="matrix">{result.nodes.map((node, i) =>
      <div key={node.bpmnId}><span>{i} · {node.name || node.bpmnId}</span><code>{result.matrix[i].join(' ')}</code></div>)}</div>
    <Raw data={result} />
  </>;
  return <>
    <h3>Cost · {result.minCost} – {result.maxCost} {result.currency}</h3>
    <p>Critical path · {result.minCriticalPathDuration} – {result.maxCriticalPathDuration} {result.timeUnit}</p>
    <p>Duration bound · {result.maxDurationBound} {result.timeUnit}</p>
    {result.notes.map(note => <p key={note}>{note}</p>)}
    <Raw data={result} />
  </>;
}

export function Analysis({ id, run }: { id: string; run: (job: () => Promise<void>) => void }) {
  const [result, setResult] = useState<Result>();
  const [index, setIndex] = useState('0');
  function show(query: () => Promise<Result>) {
    setResult(undefined);
    run(async () => setResult(await query()));
  }
  return <div className="analysis">
    <h2>Process analysis</h2>
    <div className="row">
      <button onClick={() => show(() => api.count(id))}>Count scenarios</button>
      <button onClick={() => show(() => api.scenarios(id))}>All scenarios</button>
      <form className="row" onSubmit={e => {
        e.preventDefault();
        show(async () => [await api.scenario(id, index)]);
      }}>
        <input aria-label="Scenario index" value={index} onChange={e => setIndex(e.target.value)}
          required pattern="[0-9]+" inputMode="numeric" maxLength={19} />
        <button>Get scenario</button>
      </form>
    </div>
    <div className="row">
      <button onClick={() => show(() => api.limits(id, 'Planned'))}>Planned limits</button>
      <button onClick={() => show(() => api.limits(id, 'Pessimistic'))}>Pessimistic limits</button>
      <button onClick={() => show(() => api.matrix(id))}>Dependency matrix</button>
    </div>
    <div className="row">
      <button className="primary" onClick={() => show(() => api.optimize(id, 'Time'))}>Minimize time</button>
      <button className="primary" onClick={() => show(() => api.optimize(id, 'Cost'))}>Minimize cost</button>
    </div>
    <section aria-live="polite">{result && <Results result={result} />}</section>
  </div>;
}
