import { useService } from 'bpmn-js-properties-panel';
import { TextFieldEntry } from '@bpmn-io/properties-panel';

export function TimeEntry(props: any) {
  const { element, id } = props;
  const modeling = useService('modeling');
  const debounce = useService('debounceInput');
  const translate = useService('translate');

  const getValue = () => element.businessObject.time ?? element.businessObject.duration ?? '';

  const setValue = (value: string) => {
    modeling.updateProperties(element, {
      time: value || undefined,
      duration: undefined,
    });
  };

  return TextFieldEntry({
    element,
    id,
    label: translate ? translate('Time') : 'Time',
    description: 'Execution duration (e.g. 15m, 2h)',
    getValue,
    setValue,
    debounce,
  });
}
