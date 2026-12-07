import { useLayoutContext } from '../../context/useLayoutContext'
import { basePath } from '../../helpers'

const ThemeToggler = () => {
  const { theme, changeTheme } = useLayoutContext()

  const toggleTheme = () => {
    if (theme === 'dark') {
      changeTheme('light')
      return
    }
    changeTheme('dark')
    return
  }
  return (
    <button type="button" className="btn btn-system" onClick={toggleTheme} aria-label={theme === 'dark' ? 'Licht thema' : 'Donker thema'}>
      {theme === 'dark' ? (
        <svg className="sa-icon sa-icon-2x sa-mode-light">
          <use href={`${basePath}/icons/sprite.svg#sun`}></use>
        </svg>
      ) : (
        <svg className="sa-icon sa-icon-2x sa-mode-dark">
          <use href={`${basePath}/icons/sprite.svg#moon`}></use>
        </svg>
      )}
    </button>
  )
}

export default ThemeToggler
