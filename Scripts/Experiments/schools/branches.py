"""把六门主线实际学会的五种身份单独成片，避免把高境原术当成进阶。"""
import finish
import render

render.folder=finish.folder
finish.films.folder=finish.folder
finish.films.out=finish.folder/'film'
finish.continuous.output=finish.folder/'continuous'
if __name__=='__main__':
    parts=[]
    for k in finish.schools:
        render.clips(k,'tier')
        data=finish.read(finish.films.out/(k+'-tier.json'))
        parts.append((finish.films.out/data['video'],data['frames'],data['school']+' · '+data['great']))
    finish.continuous.join('进阶与巨相',parts)
