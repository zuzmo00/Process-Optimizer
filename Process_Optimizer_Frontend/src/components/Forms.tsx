import { useState } from 'react';
import type { Project, Settings } from '../services/api';

export function AuthForm({ submit }: {
  submit: (email: string, password: string, displayName?: string) => void;
}) {
  const [register, setRegister] = useState(false);
  return <form className="fields" onSubmit={event => {
    event.preventDefault();
    const data = new FormData(event.currentTarget);
    submit(String(data.get('email')).trim(), String(data.get('password')),
      register ? String(data.get('displayName')).trim() : undefined);
  }}>
    <h2>{register ? 'Create account' : 'Sign in'}</h2>
    {register && <label>Display name<input name="displayName" required minLength={2} maxLength={100} autoComplete="name" /></label>}
    <label>Email<input name="email" type="email" required maxLength={254} autoComplete="email" /></label>
    <label>Password<input name="password" type="password" required minLength={register ? 15 : 1} maxLength={128}
      autoComplete={register ? 'new-password' : 'current-password'} /></label>
    {register && <small>Use 15–128 characters.</small>}
    <button className="primary">{register ? 'Register and sign in' : 'Sign in'}</button>
    <button type="button" onClick={() => setRegister(!register)}>{register ? 'Use existing account' : 'Create account'}</button>
  </form>;
}

export function ProjectForm({ project, submit, remove }: {
  project: Project | null;
  submit: (settings: Settings) => void;
  remove: () => void;
}) {
  return <form className="fields" onSubmit={event => {
    event.preventDefault();
    const data = new FormData(event.currentTarget);
    submit({
      name: String(data.get('name')).trim(), description: String(data.get('description')).trim() || null,
      timeUnit: data.get('timeUnit') as Settings['timeUnit'], currency: String(data.get('currency')).toUpperCase(),
    });
  }}>
    <h2>{project ? 'Project settings' : 'New project'}</h2>
    <label>Name<input name="name" required maxLength={100} pattern=".*\S.*" defaultValue={project?.name} /></label>
    <label>Description<textarea name="description" maxLength={1000} defaultValue={project?.description ?? ''} /></label>
    <div className="row">
      <label>Time unit<select name="timeUnit" defaultValue={project?.timeUnit ?? 'Days'}>
        {['Minutes', 'Hours', 'Days', 'Weeks'].map(unit => <option key={unit}>{unit}</option>)}
      </select></label>
      <label>Currency<input name="currency" required pattern="[A-Za-z]{3}" maxLength={3} defaultValue={project?.currency ?? 'EUR'} /></label>
    </div>
    <small>{project ? 'Changing units does not convert stored numbers.' : 'Your drawing stays in the editor. Click Save diagram afterwards to store it in this project.'}</small>
    <button className="primary">{project ? 'Update project' : 'Create project'}</button>
    {project && <button className="danger" type="button" onClick={remove}>Delete project</button>}
  </form>;
}
