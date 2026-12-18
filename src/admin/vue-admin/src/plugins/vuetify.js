import { createVuetify } from 'vuetify'
import * as components from 'vuetify/components'
import * as directives from 'vuetify/directives'
import { zhHans } from 'vuetify/locale'

export default createVuetify({
    components,
    directives,
    icons: {
        defaultSet: 'mdi'
    },
    locale: {
        locale: 'zhHans',
        fallback: 'en',
        messages: { zhHans }
    },
    theme: {
        defaultTheme: 'light',
        themes: {
            light: {
                dark: false,
                colors: {
                    p: '#1976D2',
                    primary: '#1976D2',
                    secondary: '#424242',
                    accent: '#82B1FF',
                    error: '#FF5252',
                    info: '#2196F3',
                    success: '#4CAF50',
                    warning: '#FFC107',
                    background: '#FFFFFF',
                    surface: '#FFFFFF'
                }
            }
        }
    }
});
