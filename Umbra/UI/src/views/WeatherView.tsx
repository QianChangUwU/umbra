import type { CSSProperties } from 'react';
import type { WeatherContent } from '../bridge';
import { PopupIcon } from './PopupIcon';

/** The weather forecast popup (classic: WeatherWidgetPopup, popup_weather.xml). */
export function WeatherView({ content }: { content: WeatherContent }) {
  return (
    <div className="umbra-weather" style={{ '--weather': content.color } as CSSProperties}>
      <div className="umbra-weather-bg">
        <div className="top" />
        <div className="bottom" />
      </div>
      <div className="umbra-weather-header">
        <PopupIcon icon={{ kind: 'gameIcon', value: content.icon }} size={48} />
        <div className="umbra-weather-text">
          <div className="umbra-weather-name">{content.name}</div>
          <div className="umbra-weather-zone">{content.zone}</div>
        </div>
      </div>
      <div className="umbra-weather-body">
        {content.items.map((item, i) => (
          <div key={i} className="umbra-weather-item">
            <PopupIcon icon={{ kind: 'gameIcon', value: item.icon }} size={32} />
            <div className="umbra-weather-text">
              <div className="umbra-weather-item-name">{item.name}</div>
              <div className="umbra-weather-item-time">{item.time}</div>
            </div>
          </div>
        ))}
      </div>
    </div>
  );
}
