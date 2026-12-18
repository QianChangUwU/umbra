import { useEffect, useState } from 'react';
import { Channels, openClassicSettings, type SettingsTabsState } from '../bridge';
import { WindowShell } from '../components/WindowShell';
import { FormView } from '../forms/FormView';
import { ToolbarView } from './ToolbarView';
import { ToolbarCssView } from './ToolbarCssView';
import { useDalamudChannel } from '../lib/dalamud-webview/react';
import logo from '../../../images/logo.png';

export function SettingsView() {
  const state = useDalamudChannel<SettingsTabsState>(Channels.settingsTabs);
  const tabs = state?.tabs ?? [];
  const [activeId, setActiveId] = useState<string>();

  useEffect(() => {
    if (!activeId && tabs.length > 0) setActiveId(tabs[0].id);
  }, [activeId, tabs]);

  const focusSeq = state?.focus?.seq;
  useEffect(() => {
    if (state?.focus) setActiveId(state.focus.tab);
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [focusSeq]);

  const active = tabs.find(t => t.id === activeId);

  return (
    <WindowShell title="Umbra 设置" icon={logo} footer={<span className="umbra-muted">{state?.version ?? ''}</span>}>
      <div className="umbra-settings">
        <nav className="umbra-settings-tabs">
          {tabs.map(tab => (
            <button
              key={tab.id}
              className={'umbra-settings-tab' + (tab.id === activeId ? ' is-active' : '')}
              onClick={() => setActiveId(tab.id)}
            >
              {tab.name}
            </button>
          ))}
        </nav>
        <main className="umbra-settings-content">
          {active?.view === 'toolbar' && <ToolbarView />}
          {active?.view === 'toolbar-css' && <ToolbarCssView />}
          {active?.form && <FormView key={active.form} formId={active.form} />}
          {active && !active.form && !active.view && (
            <div className="umbra-placeholder">
              <p>“{active.name}”还没有迁移到新版界面。</p>
              <button className="umbra-button" onClick={() => void openClassicSettings(active.id)}>
                在经典设置中打开
              </button>
            </div>
          )}
        </main>
      </div>
    </WindowShell>
  );
}
