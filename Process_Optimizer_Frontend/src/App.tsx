import { useCallback, useEffect, useRef, useState } from 'react';
import { HeaderBar } from './components/HeaderBar';
import { BpmnCanvas } from './components/BpmnCanvas';
import { JsonPreviewModal } from './components/JsonPreviewModal';
import { AuthForm, ProjectForm } from './components/Forms';
import { Analysis } from './components/Analysis';
import { ProcessExporter } from './services/ProcessExporter';
import { prepareXml } from './services/diagramXml';
import { api, session, SessionExpired, download, type User, type Project, type Diagram } from './services/api';
import { initialDiagramXml } from './constants/initialDiagramXml';
import 'bpmn-js/dist/assets/diagram-js.css';
import 'bpmn-js/dist/assets/bpmn-font/css/bpmn.css';
import '@bpmn-io/properties-panel/assets/properties-panel.css';
import './App.css';

type Panel = 'auth' | 'projects' | 'new' | 'settings' | 'analysis' | null;

export default function App() {
  const modeler = useRef<any>(null);
  const expired = useRef<{ owner: string; project: Project; diagram: Diagram | null } | null>(null);
  const dialog = useRef<HTMLDialogElement>(null);
  const [ready, setReady] = useState(false);
  const [user, setUser] = useState<User | null>(null);
  const [projects, setProjects] = useState<Awaited<ReturnType<typeof api.list>>>([]);
  const [project, setProject] = useState<Project | null>(null);
  const [diagram, setDiagram] = useState<Diagram | null>(null);
  const [dirty, setDirty] = useState(false);
  const [preview, setPreview] = useState<string | null>(null);
  const [panel, setPanel] = useState<Panel>(null);
  const [busy, setBusy] = useState(!!session.token());
  const [error, setError] = useState('');

  const onReady = useCallback((editor: any) => {
    modeler.current = editor;
    setReady(!!editor);
    editor?.on('commandStack.changed', () => setDirty(true));
  }, [setDirty, setReady]);

  function open(next: Panel) {
    setError('');
    setPanel(next);
  }

  useEffect(() => {
    if (panel) dialog.current?.showModal();
    else dialog.current?.close();
  }, [panel]);

  useEffect(() => {
    if (!dirty) return;
    function warn(event: BeforeUnloadEvent) {
      event.preventDefault();
      event.returnValue = true;
    }
    window.addEventListener('beforeunload', warn);
    return () => window.removeEventListener('beforeunload', warn);
  }, [dirty]);

  function clearSession() {
    session.end();
    setUser(null);
    setProjects([]);
    setProject(null);
    setDiagram(null);
  }

  async function run(job: () => Promise<void>) {
    setBusy(true);
    setError('');
    try {
      await job();
    } catch (err) {
      if (err instanceof SessionExpired) {
        if (user && project) {
          expired.current = { owner: user.id, project, diagram };
          setDirty(true);
        }
        clearSession();
        setPanel('auth');
      }
      setError(err instanceof Error ? err.message : 'Request failed.');
    } finally {
      setBusy(false);
    }
  }

  useEffect(() => {
    if (!session.token()) return;
    let active = true;
    api.me().then(account => {
      if (active) setUser(account);
    }).catch(err => {
      if (active) {
        session.end();
        setError(err.message);
      }
    }).finally(() => { if (active) setBusy(false); });
    return () => { active = false; };
  }, []);

  async function listProjects() {
    setProjects(await api.list());
    open('projects');
  }

  async function loadXml(xml: string) {
    const editor = modeler.current;
    const previous = await editor.saveXML();
    try {
      await editor.importXML(xml);
    } catch {
      await editor.importXML(previous.xml);
      throw new Error('Cannot open this BPMN diagram. Check its layout and XML.');
    }
    editor.get('canvas').zoom('fit-viewport');
    setDirty(false);
  }

  function canDiscard() {
    return !dirty || window.confirm('Discard unsaved changes to this drawing?');
  }

  function selectProject(id: string) {
    if (!canDiscard()) return;
    run(async () => {
      const [details, saved] = await Promise.all([api.get(id), api.diagram(id)]);
      await loadXml(saved.bpmnXml);
      setProject(details);
      setDiagram(saved);
      open(null);
    });
  }

  function save(asJson: boolean) {
    if (!project) return;
    if (asJson && !window.confirm('Replace the stored diagram with generated BPMN? This resets layout and drops extensions outside the JSON format.')) return;
    run(async () => {
      const editor = modeler.current;
      const saved = asJson
        ? await api.saveJson(project.id, await new ProcessExporter(editor).export())
        : await api.save(project.id, prepareXml((await editor.saveXML({ format: true })).xml, project));
      if (asJson) await loadXml(saved.bpmnXml);
      setDiagram(saved);
      setDirty(false);
    });
  }

  const feedback = error ? <div role="alert">{error}</div> : busy ? <div role="status">Working…</div> : null;
  return <>
    <main inert={busy || !!preview}>
      <HeaderBar>
        <span className="project-title">{project?.name ?? 'Local diagram'}{dirty && ' • Unsaved'}</span>
        {user ? <>
          <span title={user.email}>{user.displayName}</span>
          <button onClick={() => run(listProjects)}>Projects</button>
          <button onClick={() => open('new')}>New project</button>
          {project && <button onClick={() => open('settings')}>Settings</button>}
          <button onClick={() => {
            if (canDiscard()) run(async () => {
              await loadXml(initialDiagramXml);
              clearSession();
            });
          }}>Sign out</button>
        </> : <button className="primary" onClick={() => open('auth')}>Sign in</button>}
      </HeaderBar>
      <div className="actions row">
        <button disabled={!ready} onClick={() => run(async () => {
          const data = await new ProcessExporter(modeler.current).export();
          setPreview(JSON.stringify(data, null, 2));
        })}>Preview JSON</button>
        {project ? <>
          <button className="primary" onClick={() => save(false)}>Save diagram</button>
          <button onClick={() => save(true)}>Save as JSON</button>
          <button disabled={dirty} onClick={() => run(async () =>
            download(await api.file(project.id), project.name + '.bpmn'))}>Download BPMN</button>
          <button disabled={dirty} onClick={() => open('analysis')}>Analyze</button>
          <small>{project.timeUnit} · {project.currency} · {dirty ? 'Save to analyze or download' :
            diagram && 'Saved · ' + diagram.errorCount + ' errors · ' + diagram.warningCount + ' warnings' + (diagram.isOptimizable ? '' : ' · Cannot optimize')}</small>
        </> : <small>{user ? 'Open or create a project to save.' : 'Sign in to save and analyze your diagram.'}</small>}
      </div>
      {!panel && feedback}
      <BpmnCanvas onModelerReady={onReady} />
    </main>
    <dialog ref={dialog} onCancel={e => { e.preventDefault(); if (!busy) open(null); }}>
      <button className="close" disabled={busy} aria-label="Close" onClick={() => open(null)}>×</button>
      {feedback}
      <fieldset disabled={busy || !ready}>
        {panel === 'auth' && <AuthForm submit={(email, password, name) => run(async () => {
          if (name !== undefined) await api.register(name, email, password);
          const login = await api.login(email, password);
          const previous = expired.current;
          if (previous && previous.owner !== login.user.id) {
            if (!canDiscard()) return;
            await loadXml(initialDiagramXml);
          }
          expired.current = null;
          session.start(login.accessToken);
          setUser(login.user);
          if (previous?.owner === login.user.id) {
            setProject(previous.project);
            setDiagram(previous.diagram);
            open(null);
            return;
          }
          open(null);
          await listProjects();
        })} />}
        {panel === 'projects' && <div className="fields">
          <h2>My projects</h2>
          <button className="primary" onClick={() => open('new')}>New project</button>
          {!projects.length && <p>No projects yet.</p>}
          {projects.map(p => <button key={p.id} onClick={() => selectProject(p.id)}>{p.name}</button>)}
        </div>}
        {(panel === 'new' || panel === 'settings') && <ProjectForm project={panel === 'new' ? null : project}
          submit={settings => run(async () => {
            if (panel === 'settings' && project) {
              await api.update(project.id, settings);
              setProject({ ...project, ...settings });
            } else {
              setProject(await api.create(settings));
              setDiagram(null);
              setDirty(true);
            }
            open(null);
          })}
          remove={() => {
            if (project && window.confirm('Permanently delete “' + project.name + '” and its diagram?')) {
              run(async () => {
                await api.remove(project.id);
                setProject(null);
                setDiagram(null);
                open(null);
                await loadXml(initialDiagramXml);
              });
            }
          }} />}
        {panel === 'analysis' && project && <Analysis id={project.id} run={run} />}
      </fieldset>
    </dialog>
    {preview && <JsonPreviewModal json={preview} onClose={() => setPreview(null)} />}
  </>;
}
